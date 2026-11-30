using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Sift.Models;

namespace Sift.Core
{
    /// <summary>
    /// Central state coordinator for Profiles, Spaces, Tabs, Pins, Pin/Live Folders,
    /// Tab Groups, Split View, Bookmarks, History, Site Styles, Site Zoom, Archived Tabs,
    /// Downloads, Curtain rules, and Settings.
    /// </summary>
    public sealed class BrowserManager
    {
        public AppSettings Settings { get; private set; }
        public List<ProfileModel> Profiles { get; private set; } = new List<ProfileModel>();
        public List<SpaceModel> Spaces { get; private set; } = new List<SpaceModel>();
        public string ActiveSpaceId { get; private set; } = SpaceModel.DefaultId;

        private readonly Dictionary<string, List<TabModel>> _spaceTabs = new Dictionary<string, List<TabModel>>();
        private readonly Dictionary<string, List<TabGroupModel>> _spaceGroups = new Dictionary<string, List<TabGroupModel>>();
        private readonly Dictionary<string, List<PinFolderModel>> _spacePinFolders = new Dictionary<string, List<PinFolderModel>>();
        private readonly Dictionary<string, List<SplitLayoutModel>> _spaceSplits = new Dictionary<string, List<SplitLayoutModel>>();
        private readonly Dictionary<string, string> _spaceActiveTabId = new Dictionary<string, string>();
        private readonly Stack<TabModel> _closedTabs = new Stack<TabModel>();
        private readonly List<string> _mruTabIds = new List<string>();
        private Dictionary<string, double> _siteZoom = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);

        public List<BookmarkItem> Bookmarks { get; private set; } = new List<BookmarkItem>();
        public List<HistoryEntry> History { get; private set; } = new List<HistoryEntry>();
        public List<ArchivedTabEntry> ArchivedTabs { get; private set; } = new List<ArchivedTabEntry>();
        public List<DownloadItemModel> Downloads { get; } = new List<DownloadItemModel>();
        public CurtainHider Curtain { get; } = new CurtainHider();
        public SiteStylesManager SiteStyles { get; } = new SiteStylesManager();

        public event Action StateChanged;
        public event Action<TabModel> ActiveTabChanged;
        public event Action<TabModel> TabSuspendedRequested;
        public event Action<TabModel> TabDisposed;
        public event Action DownloadsChanged;

        public ProfileModel ActiveProfile =>
            Profiles.FirstOrDefault(p => p.Id == Settings.ActiveProfileId) ?? Profiles.First();

        public List<SpaceModel> ProfileSpaces
        {
            get
            {
                string pid = ActiveProfile.Id;
                var list = Spaces.Where(s => (s.ProfileId ?? ProfileModel.PersonalId) == pid).ToList();
                return list.Count > 0 ? list : Spaces;
            }
        }

        public SpaceModel ActiveSpace =>
            Spaces.FirstOrDefault(s => s.Id == ActiveSpaceId) ?? ProfileSpaces.First();

        public List<TabModel> CurrentTabs =>
            _spaceTabs.TryGetValue(ActiveSpaceId, out var list) ? list : new List<TabModel>();

        public List<TabGroupModel> CurrentGroups =>
            _spaceGroups.TryGetValue(ActiveSpaceId, out var list) ? list : new List<TabGroupModel>();

        public List<PinFolderModel> CurrentPinFolders =>
            _spacePinFolders.TryGetValue(ActiveSpaceId, out var list) ? list : new List<PinFolderModel>();

        public List<SplitLayoutModel> CurrentSplits =>
            _spaceSplits.TryGetValue(ActiveSpaceId, out var list) ? list : new List<SplitLayoutModel>();

        public int SleepingTabCount => AllTabs().Count(t => t.IsSleeping);

        public TabModel ActiveTab
        {
            get
            {
                var tabs = CurrentTabs;
                if (_spaceActiveTabId.TryGetValue(ActiveSpaceId, out string aid))
                {
                    var found = tabs.FirstOrDefault(t => t.Id == aid);
                    if (found != null) return found;
                }
                return tabs.FirstOrDefault();
            }
        }

        public SplitLayoutModel ActiveSplit
        {
            get
            {
                if (!Settings.SplitViewEnabled) return null;
                var active = ActiveTab;
                if (active == null) return null;
                return CurrentSplits.FirstOrDefault(s => s.TabIds.Contains(active.Id));
            }
        }

        public List<TabModel> VisibleStageTabs
        {
            get
            {
                var split = ActiveSplit;
                if (split != null && split.TabIds.Count > 1)
                {
                    var list = split.TabIds
                        .Select(id => CurrentTabs.FirstOrDefault(t => t.Id == id))
                        .Where(t => t != null)
                        .ToList();
                    if (list.Count > 1) return list;
                }
                var active = ActiveTab;
                return active != null ? new List<TabModel> { active } : new List<TabModel>();
            }
        }

        public void Initialize()
        {
            Settings = JsonStore.Read("settings.json", () => new AppSettings());
            if (string.IsNullOrWhiteSpace(Settings.DownloadsDirectory))
            {
                Settings.DownloadsDirectory = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            }
            if (Settings.SiteShortcuts == null || Settings.SiteShortcuts.Count == 0)
            {
                Settings.SiteShortcuts = new AppSettings().SiteShortcuts;
            }
            ThemeManager.SetLook(Settings.Look);

            Profiles = JsonStore.Read("profiles.json", () => new List<ProfileModel> { new ProfileModel() });
            if (Profiles.Count == 0) Profiles.Add(new ProfileModel());
            if (!Profiles.Any(p => p.Id == ProfileModel.PersonalId))
                Profiles.Insert(0, new ProfileModel());
            if (!Profiles.Any(p => p.Id == Settings.ActiveProfileId))
                Settings.ActiveProfileId = Profiles[0].Id;

            Spaces = JsonStore.Read("spaces.json", () => new List<SpaceModel> { new SpaceModel() });
            if (Spaces.Count == 0) Spaces.Add(new SpaceModel());
            if (!Spaces.Any(s => s.Id == SpaceModel.DefaultId))
                Spaces.Insert(0, new SpaceModel());

            LoadProfileData();
            ArchivedTabs = JsonStore.Read("archived-tabs.json", () => new List<ArchivedTabEntry>());
            _siteZoom = new Dictionary<string, double>(
                JsonStore.Read("site-zoom.json", () => new Dictionary<string, double>()),
                StringComparer.OrdinalIgnoreCase);

            Curtain.Load();
            SiteStyles.Load();

            foreach (var space in Spaces)
            {
                LoadSpaceSession(space);
            }
            ActiveSpaceId = ProfileSpaces[0].Id;
            EnsureSpaceHasTab(ActiveSpaceId);
            if (ActiveTab != null) TouchMru(ActiveTab.Id);
        }

        private void EnsureSpaceHasTab(string spaceId)
        {
            if (!_spaceTabs.TryGetValue(spaceId, out var tabs))
            {
                tabs = new List<TabModel>();
                _spaceTabs[spaceId] = tabs;
            }
            if (tabs.Count == 0)
            {
                var t = CreateTabObject("", false, spaceId);
                tabs.Add(t);
                _spaceActiveTabId[spaceId] = t.Id;
                TouchMru(t.Id);
            }
        }

        private string BookmarksFileName(string profileId) =>
            profileId == ProfileModel.PersonalId ? "bookmarks.json" : $"bookmarks-{profileId}.json";

        private string HistoryFileName(string profileId) =>
            profileId == ProfileModel.PersonalId ? "history.json" : $"history-{profileId}.json";

        private void LoadProfileData()
        {
            Bookmarks = JsonStore.Read(BookmarksFileName(ActiveProfile.Id), () => new List<BookmarkItem>());
            History = JsonStore.Read(HistoryFileName(ActiveProfile.Id), () => new List<HistoryEntry>());
        }

        private string SessionFileName(string spaceId)
        {
            return spaceId == SpaceModel.DefaultId ? "session.json" : $"session-{spaceId}.json";
        }

        private void LoadSpaceSession(SpaceModel space)
        {
            var data = JsonStore.Read(SessionFileName(space.Id), () => new SpaceSessionData { SpaceId = space.Id });
            var tabs = new List<TabModel>();
            foreach (var e in data.Tabs ?? new List<TabEntryData>())
            {
                bool keep = !Settings.StartFresh || !string.IsNullOrEmpty(e.PinGlyph) || !string.IsNullOrEmpty(e.CustomName) || !string.IsNullOrEmpty(e.GroupId);
                if (!keep) continue;
                tabs.Add(new TabModel
                {
                    Id = string.IsNullOrEmpty(e.Id) ? Guid.NewGuid().ToString("N") : e.Id,
                    Url = e.Url ?? "",
                    Title = e.Title ?? "New Tab",
                    CustomName = e.CustomName,
                    PinGlyph = e.PinGlyph,
                    PinHomeUrl = e.PinHomeUrl,
                    PinId = e.PinId,
                    PinFolderId = e.PinFolderId,
                    IsPinnedRow = e.IsPinnedRow,
                    GroupId = e.GroupId,
                    IsMuted = e.IsMuted,
                    KeepAwake = e.KeepAwake,
                    SpaceId = space.Id,
                    LastTouchedUtcTicks = e.LastTouchedUtcTicks > 0 ? e.LastTouchedUtcTicks : DateTime.UtcNow.Ticks,
                    ZoomFactor = e.ZoomFactor > 0.2 ? e.ZoomFactor : GetZoomForUrl(e.Url),
                    IsSleeping = !string.IsNullOrWhiteSpace(e.Url) && e.Url != "about:blank"
                });
            }

            if (Settings.StartFresh || tabs.Count == 0)
            {
                if (!tabs.Any(t => t.IsBlank))
                {
                    var fresh = CreateTabObject("", false, space.Id);
                    tabs.Add(fresh);
                    _spaceActiveTabId[space.Id] = fresh.Id;
                }
            }
            else
            {
                var active = tabs.FirstOrDefault(t => t.Id == data.ActiveTabId) ?? tabs.FirstOrDefault();
                _spaceActiveTabId[space.Id] = active?.Id;
            }

            _spaceTabs[space.Id] = tabs;
            _spaceGroups[space.Id] = data.Groups ?? new List<TabGroupModel>();
            _spacePinFolders[space.Id] = data.PinFolders ?? new List<PinFolderModel>();
            _spaceSplits[space.Id] = (data.Splits ?? new List<SplitLayoutModel>())
                .Where(s => s.TabIds != null && s.TabIds.Count(id => tabs.Any(t => t.Id == id)) >= 2)
                .ToList();
        }

        public void SaveSettings() => JsonStore.Write("settings.json", Settings);
        public void SaveProfiles() => JsonStore.Write("profiles.json", Profiles);
        public void SaveSpaces() => JsonStore.Write("spaces.json", Spaces);
        public void SaveBookmarks() => JsonStore.Write(BookmarksFileName(ActiveProfile.Id), Bookmarks);
        public void SaveHistory() => JsonStore.Write(HistoryFileName(ActiveProfile.Id), History.Take(4000).ToList());
        public void SaveArchivedTabs() => JsonStore.Write("archived-tabs.json", ArchivedTabs.Take(300).ToList());

        public void SaveSession(string spaceId = null)
        {
            string targetId = spaceId ?? ActiveSpaceId;
            if (!_spaceTabs.ContainsKey(targetId)) return;

            var tabs = _spaceTabs[targetId].Where(t => !t.IsPrivate).Select(t => new TabEntryData
            {
                Id = t.Id,
                Url = t.Url,
                Title = t.Title,
                CustomName = t.CustomName,
                PinGlyph = t.PinGlyph,
                PinHomeUrl = t.PinHomeUrl,
                PinId = t.PinId,
                PinFolderId = t.PinFolderId,
                IsPinnedRow = t.IsPinnedRow,
                GroupId = t.GroupId,
                IsMuted = t.IsMuted,
                KeepAwake = t.KeepAwake,
                LastTouchedUtcTicks = t.LastTouchedUtcTicks,
                ZoomFactor = t.ZoomFactor
            }).ToList();

            var data = new SpaceSessionData
            {
                SpaceId = targetId,
                ActiveTabId = _spaceActiveTabId.TryGetValue(targetId, out var aid) ? aid : null,
                Tabs = tabs,
                Groups = _spaceGroups.TryGetValue(targetId, out var g) ? g : new List<TabGroupModel>(),
                PinFolders = _spacePinFolders.TryGetValue(targetId, out var pf) ? pf : new List<PinFolderModel>(),
                Splits = _spaceSplits.TryGetValue(targetId, out var s) ? s : new List<SplitLayoutModel>()
            };
            JsonStore.Write(SessionFileName(targetId), data);
        }

        public void SaveAllSessions()
        {
            SaveSettings();
            SaveProfiles();
            SaveSpaces();
            foreach (var s in Spaces) SaveSession(s.Id);
            SaveHistory();
            SaveBookmarks();
            SaveArchivedTabs();
            JsonStore.Write("site-zoom.json", _siteZoom);
        }

        // Profiles
        public ProfileModel CreateProfile(string name)
        {
            string clean = string.IsNullOrWhiteSpace(name) ? "Work" : name.Trim();
            var prof = new ProfileModel
            {
                Id = Guid.NewGuid().ToString("N"),
                Name = clean,
                Badge = clean.Substring(0, 1).ToUpperInvariant()
            };
            Profiles.Add(prof);
            var sp = new SpaceModel
            {
                Id = Guid.NewGuid().ToString("N"),
                Name = clean,
                ColorIndex = (Spaces.Count % 5) + 1,
                ProfileId = prof.Id,
                SharesSignIns = false
            };
            Spaces.Add(sp);
            _spaceTabs[sp.Id] = new List<TabModel>();
            _spaceGroups[sp.Id] = new List<TabGroupModel>();
            _spacePinFolders[sp.Id] = new List<PinFolderModel>();
            _spaceSplits[sp.Id] = new List<SplitLayoutModel>();
            EnsureSpaceHasTab(sp.Id);
            SaveProfiles();
            SaveSpaces();
            SwitchProfile(prof.Id);
            return prof;
        }

        public void SwitchProfile(string profileId)
        {
            if (profileId == Settings.ActiveProfileId || !Profiles.Any(p => p.Id == profileId)) return;
            SaveHistory();
            SaveBookmarks();
            SaveSession(ActiveSpaceId);

            Settings.ActiveProfileId = profileId;
            SaveSettings();
            LoadProfileData();

            var targetSpace = ProfileSpaces.First();
            ActiveSpaceId = targetSpace.Id;
            EnsureSpaceHasTab(ActiveSpaceId);
            if (ActiveTab != null) ActiveTabChanged?.Invoke(ActiveTab);
            NotifyChanged();
        }

        private TabModel CreateTabObject(string url, bool isPrivate, string spaceId)
        {
            return new TabModel
            {
                Id = Guid.NewGuid().ToString("N"),
                Url = url ?? "",
                Title = string.IsNullOrWhiteSpace(url) ? (isPrivate ? "Private Tab" : "New Tab") : AddressParser.Pretty(url),
                IsPrivate = isPrivate,
                SpaceId = spaceId,
                LastTouchedUtcTicks = DateTime.UtcNow.Ticks,
                ZoomFactor = GetZoomForUrl(url)
            };
        }

        public double GetZoomForUrl(string url)
        {
            string host = ShieldBlocker.ExtractNormalizedHost(url);
            if (!string.IsNullOrEmpty(host) && _siteZoom.TryGetValue(host, out double z) && z >= 0.4 && z <= 3.0)
                return z;
            return 1.0;
        }

        public void SetZoomForHost(string url, double zoom)
        {
            string host = ShieldBlocker.ExtractNormalizedHost(url);
            if (string.IsNullOrEmpty(host)) return;
            if (Math.Abs(zoom - 1.0) < 0.02) _siteZoom.Remove(host);
            else _siteZoom[host] = zoom;
            JsonStore.Write("site-zoom.json", _siteZoom);
        }

        public TabModel NewTab(string url = "", bool isPrivate = false, bool activate = true, string groupId = null, bool nextToActive = false, bool openedFromLink = false)
        {
            var tab = CreateTabObject(url, isPrivate, ActiveSpaceId);
            tab.GroupId = groupId;
            tab.OpenedFromLink = openedFromLink;
            var tabs = CurrentTabs;
            int insertIdx = tabs.Count;
            if (nextToActive && ActiveTab != null)
            {
                int idx = tabs.IndexOf(ActiveTab);
                if (idx >= 0) insertIdx = idx + 1;
            }
            tabs.Insert(insertIdx, tab);

            if (activate) SelectTab(tab.Id);
            else { SaveSession(); NotifyChanged(); }
            return tab;
        }

        public void SelectTab(string tabId)
        {
            var tab = AllTabs().FirstOrDefault(t => t.Id == tabId);
            if (tab == null) return;
            if (tab.SpaceId != ActiveSpaceId) ActiveSpaceId = tab.SpaceId;
            tab.LastTouchedUtcTicks = DateTime.UtcNow.Ticks;
            tab.IsSleeping = false;
            _spaceActiveTabId[ActiveSpaceId] = tab.Id;

            var split = ActiveSplit;
            if (split != null) split.FocusedTabId = tab.Id;

            TouchMru(tab.Id);
            SaveSession();
            ActiveTabChanged?.Invoke(tab);
            NotifyChanged();
        }

        public void StepTab(int delta)
        {
            var tabs = CurrentTabs;
            if (tabs.Count <= 1 || ActiveTab == null) return;
            int idx = tabs.IndexOf(ActiveTab);
            SelectTab(tabs[(idx + delta + tabs.Count) % tabs.Count].Id);
        }

        public void SelectTabByIndex(int oneBasedIndex)
        {
            var tabs = CurrentTabs;
            if (tabs.Count == 0) return;
            int idx = oneBasedIndex == 9 ? tabs.Count - 1 : Math.Min(tabs.Count - 1, Math.Max(0, oneBasedIndex - 1));
            SelectTab(tabs[idx].Id);
        }

        public void CloseTab(string tabId)
        {
            var tab = AllTabs().FirstOrDefault(t => t.Id == tabId);
            if (tab == null) return;

            string spaceId = tab.SpaceId;
            if (!_spaceTabs.TryGetValue(spaceId, out var tabs)) return;
            var splits = _spaceSplits.TryGetValue(spaceId, out var spList) ? spList : new List<SplitLayoutModel>();

            int idx = tabs.IndexOf(tab);
            tabs.RemoveAt(idx);
            _mruTabIds.Remove(tab.Id);

            foreach (var sp in splits.ToList())
            {
                sp.TabIds.Remove(tab.Id);
                if (sp.TabIds.Count <= 1) splits.Remove(sp);
                else sp.Ratios = EvenRatios(sp.TabIds.Count);
            }

            if (!tab.IsPrivate && !tab.IsBlank) _closedTabs.Push(tab);
            TabDisposed?.Invoke(tab);

            string currentActiveId = _spaceActiveTabId.TryGetValue(spaceId, out var aid) ? aid : null;
            if (tabs.Count == 0)
            {
                var fresh = CreateTabObject("", false, spaceId);
                tabs.Add(fresh);
                _spaceActiveTabId[spaceId] = fresh.Id;
                if (spaceId == ActiveSpaceId) { TouchMru(fresh.Id); ActiveTabChanged?.Invoke(fresh); }
            }
            else if (string.IsNullOrEmpty(currentActiveId) || currentActiveId == tab.Id)
            {
                var next = tabs[Math.Min(idx, tabs.Count - 1)];
                _spaceActiveTabId[spaceId] = next.Id;
                next.IsSleeping = false;
                if (spaceId == ActiveSpaceId) { TouchMru(next.Id); ActiveTabChanged?.Invoke(next); }
            }

            SaveSession(spaceId);
            NotifyChanged();
        }

        public void CloseOtherTabs(string keepTabId)
        {
            var toClose = CurrentTabs.Where(t => t.Id != keepTabId && !t.IsPinned).Select(t => t.Id).ToList();
            foreach (var id in toClose) CloseTab(id);
        }

        public TabModel ReopenClosedTab()
        {
            if (_closedTabs.Count == 0) return null;
            var tab = _closedTabs.Pop();
            tab.SpaceId = ActiveSpaceId;
            tab.IsSleeping = false;
            tab.IsWebInitialized = false;
            tab.LastTouchedUtcTicks = DateTime.UtcNow.Ticks;
            CurrentTabs.Add(tab);
            SelectTab(tab.Id);
            return tab;
        }

        public TabModel DuplicateTab(string tabId)
        {
            var src = CurrentTabs.FirstOrDefault(t => t.Id == tabId);
            if (src == null) return null;
            return NewTab(src.Url, src.IsPrivate, true, src.GroupId, nextToActive: true);
        }

        public void PinTab(string tabId, bool asRow = false)
        {
            var tab = CurrentTabs.FirstOrDefault(t => t.Id == tabId);
            if (tab == null || tab.IsBlank) return;
            if (tab.IsPinned)
            {
                tab.PinGlyph = null;
                tab.PinHomeUrl = null;
                tab.PinId = null;
                tab.PinFolderId = null;
                tab.IsPinnedRow = false;
            }
            else
            {
                tab.PinGlyph = tab.GetMarkLetter(AddressParser.Pretty(tab.Url));
                tab.PinHomeUrl = tab.Url;
                tab.PinId = Guid.NewGuid().ToString("N");
                tab.IsPinnedRow = asRow;
                tab.GroupId = null;
            }
            SaveSession();
            NotifyChanged();
        }

        // Pin Folders & Live Folders
        public PinFolderModel CreatePinFolder(string title, string feedUrl = null)
        {
            var pf = new PinFolderModel
            {
                Title = string.IsNullOrWhiteSpace(title) ? "Folder" : title.Trim(),
                SpaceId = ActiveSpaceId,
                FeedUrl = string.IsNullOrWhiteSpace(feedUrl) ? null : feedUrl.Trim()
            };
            CurrentPinFolders.Add(pf);
            SaveSession();
            NotifyChanged();
            return pf;
        }

        public void AssignPinToFolder(string tabId, string folderId)
        {
            var tab = CurrentTabs.FirstOrDefault(t => t.Id == tabId);
            if (tab == null) return;
            if (!tab.IsPinned) PinTab(tab.Id, asRow: true);
            tab.PinFolderId = folderId;
            tab.IsPinnedRow = true;
            SaveSession();
            NotifyChanged();
        }

        public void TogglePinFolderCollapsed(string folderId)
        {
            var pf = CurrentPinFolders.FirstOrDefault(f => f.Id == folderId);
            if (pf == null) return;
            pf.IsCollapsed = !pf.IsCollapsed;
            SaveSession();
            NotifyChanged();
        }

        public void DeletePinFolder(string folderId)
        {
            CurrentPinFolders.RemoveAll(f => f.Id == folderId);
            foreach (var t in CurrentTabs.Where(t => t.PinFolderId == folderId))
                t.PinFolderId = null;
            SaveSession();
            NotifyChanged();
        }

        public async Task RefreshLiveFoldersAsync()
        {
            foreach (var list in _spacePinFolders.Values)
            {
                foreach (var pf in list.Where(f => !string.IsNullOrWhiteSpace(f.FeedUrl)))
                {
                    var items = await LiveFoldersService.FetchFeedAsync(pf.FeedUrl);
                    if (items.Count > 0)
                    {
                        var readUrls = new HashSet<string>(
                            (pf.FeedItems ?? new List<LiveFeedItem>()).Where(i => !i.IsUnread).Select(i => i.Url),
                            StringComparer.OrdinalIgnoreCase);
                        foreach (var it in items)
                        {
                            if (readUrls.Contains(it.Url)) it.IsUnread = false;
                        }
                        pf.FeedItems = items;
                        pf.LastRefreshedUtcTicks = DateTime.UtcNow.Ticks;
                    }
                }
            }
            SaveSession();
            NotifyChanged();
        }

        public void RenameTab(string tabId, string customName)
        {
            var tab = AllTabs().FirstOrDefault(t => t.Id == tabId);
            if (tab == null) return;
            tab.CustomName = string.IsNullOrWhiteSpace(customName) ? null : customName.Trim();
            SaveSession();
            NotifyChanged();
        }

        public void ToggleMuteTab(string tabId)
        {
            var tab = AllTabs().FirstOrDefault(t => t.Id == tabId);
            if (tab == null) return;
            tab.IsMuted = !tab.IsMuted;
            SaveSession();
            NotifyChanged();
        }

        public void ToggleKeepAwake(string tabId)
        {
            var tab = AllTabs().FirstOrDefault(t => t.Id == tabId);
            if (tab == null) return;
            tab.KeepAwake = !tab.KeepAwake;
            SaveSession();
            NotifyChanged();
        }

        public void SleepTabNow(string tabId)
        {
            var tab = AllTabs().FirstOrDefault(t => t.Id == tabId);
            if (tab == null || !tab.IsWebInitialized || tab.IsBlank) return;
            tab.IsSleeping = true;
            TabSuspendedRequested?.Invoke(tab);
            NotifyChanged();
        }

        public void MoveTabOrder(string sourceTabId, string targetTabId)
        {
            if (sourceTabId == targetTabId) return;
            var tabs = CurrentTabs;
            int srcIdx = tabs.FindIndex(t => t.Id == sourceTabId);
            int dstIdx = tabs.FindIndex(t => t.Id == targetTabId);
            if (srcIdx < 0 || dstIdx < 0) return;
            var item = tabs[srcIdx];
            tabs.RemoveAt(srcIdx);
            tabs.Insert(dstIdx, item);
            SaveSession();
            NotifyChanged();
        }

        // Spaces
        public void SwitchSpace(string spaceId)
        {
            if (spaceId == ActiveSpaceId || !Spaces.Any(s => s.Id == spaceId)) return;
            SaveSession(ActiveSpaceId);
            ActiveSpaceId = spaceId;
            EnsureSpaceHasTab(ActiveSpaceId);
            var active = ActiveTab;
            if (active != null)
            {
                active.IsSleeping = false;
                TouchMru(active.Id);
                ActiveTabChanged?.Invoke(active);
            }
            NotifyChanged();
        }

        public void SwitchSpaceByIndex(int zeroBasedIndex)
        {
            var list = ProfileSpaces;
            if (zeroBasedIndex >= 0 && zeroBasedIndex < list.Count)
                SwitchSpace(list[zeroBasedIndex].Id);
        }

        public SpaceModel CreateSpace(string name, int colorIndex, bool shareSignIns, string iconKey = "briefcase")
        {
            var s = new SpaceModel
            {
                Id = Guid.NewGuid().ToString("N"),
                Name = string.IsNullOrWhiteSpace(name) ? "Space " + (Spaces.Count + 1) : name.Trim(),
                ColorIndex = colorIndex,
                IconKey = iconKey,
                ProfileId = ActiveProfile.Id,
                SharesSignIns = shareSignIns
            };
            Spaces.Add(s);
            _spaceTabs[s.Id] = new List<TabModel>();
            _spaceGroups[s.Id] = new List<TabGroupModel>();
            _spacePinFolders[s.Id] = new List<PinFolderModel>();
            _spaceSplits[s.Id] = new List<SplitLayoutModel>();
            EnsureSpaceHasTab(s.Id);
            SaveSpaces();
            SwitchSpace(s.Id);
            return s;
        }

        public void DeleteSpace(string spaceId)
        {
            if (spaceId == SpaceModel.DefaultId || ProfileSpaces.Count <= 1) return;
            var tabs = _spaceTabs.TryGetValue(spaceId, out var list) ? list.ToList() : new List<TabModel>();
            foreach (var t in tabs) TabDisposed?.Invoke(t);
            Spaces.RemoveAll(s => s.Id == spaceId);
            _spaceTabs.Remove(spaceId);
            _spaceGroups.Remove(spaceId);
            _spacePinFolders.Remove(spaceId);
            _spaceSplits.Remove(spaceId);
            _spaceActiveTabId.Remove(spaceId);
            try { File.Delete(JsonStore.FilePath(SessionFileName(spaceId))); } catch { }
            SaveSpaces();
            if (ActiveSpaceId == spaceId) SwitchSpace(ProfileSpaces[0].Id);
            else NotifyChanged();
        }

        // Tab Groups
        public TabGroupModel CreateGroup(string title, string initialTabId = null)
        {
            var g = new TabGroupModel
            {
                Title = string.IsNullOrWhiteSpace(title) ? "Group" : title.Trim(),
                ColorHex = "#3B82F6"
            };
            CurrentGroups.Add(g);
            if (!string.IsNullOrEmpty(initialTabId))
            {
                var tab = CurrentTabs.FirstOrDefault(t => t.Id == initialTabId);
                if (tab != null) { tab.GroupId = g.Id; tab.PinGlyph = null; }
            }
            SaveSession();
            NotifyChanged();
            return g;
        }

        public void ToggleGroupCollapsed(string groupId)
        {
            var g = CurrentGroups.FirstOrDefault(x => x.Id == groupId);
            if (g == null) return;
            g.IsCollapsed = !g.IsCollapsed;
            SaveSession();
            NotifyChanged();
        }

        public void FoldAllGroups(bool collapsed)
        {
            foreach (var g in CurrentGroups) g.IsCollapsed = collapsed;
            SaveSession();
            NotifyChanged();
        }

        public void AssignTabToGroup(string tabId, string groupId)
        {
            var tab = CurrentTabs.FirstOrDefault(t => t.Id == tabId);
            if (tab == null) return;
            tab.GroupId = groupId;
            SaveSession();
            NotifyChanged();
        }

        // Split View
        public void SplitCurrentTab(string withTabId = null)
        {
            if (!Settings.SplitViewEnabled) Settings.SplitViewEnabled = true;
            var active = ActiveTab;
            if (active == null) return;

            var existing = ActiveSplit;
            if (existing != null)
            {
                if (withTabId != null && !existing.TabIds.Contains(withTabId) && existing.TabIds.Count < 3)
                {
                    existing.TabIds.Add(withTabId);
                    existing.Ratios = EvenRatios(existing.TabIds.Count);
                    SelectTab(withTabId);
                    return;
                }
                if (withTabId == null && existing.TabIds.Count < 3)
                {
                    var fresh = NewTab("", active.IsPrivate, false, active.GroupId, nextToActive: true);
                    existing.TabIds.Add(fresh.Id);
                    existing.Ratios = EvenRatios(existing.TabIds.Count);
                    SelectTab(fresh.Id);
                    return;
                }
            }

            TabModel partner = withTabId != null
                ? CurrentTabs.FirstOrDefault(t => t.Id == withTabId)
                : NewTab("", active.IsPrivate, false, active.GroupId, nextToActive: true);

            if (partner == null || partner.Id == active.Id) return;

            foreach (var sp in CurrentSplits.ToList())
            {
                sp.TabIds.Remove(partner.Id);
                if (sp.TabIds.Count <= 1) CurrentSplits.Remove(sp);
            }

            CurrentSplits.Add(new SplitLayoutModel
            {
                TabIds = new List<string> { active.Id, partner.Id },
                Ratios = EvenRatios(2),
                FocusedTabId = partner.Id
            });
            SelectTab(partner.Id);
        }

        public void FocusSplitDelta(int delta)
        {
            var split = ActiveSplit;
            if (split == null || split.TabIds.Count < 2 || ActiveTab == null) return;
            int idx = split.TabIds.IndexOf(ActiveTab.Id);
            if (idx < 0) return;
            SelectTab(split.TabIds[(idx + delta + split.TabIds.Count) % split.TabIds.Count]);
        }

        public void SwapSplitPanes()
        {
            var split = ActiveSplit;
            if (split == null || split.TabIds.Count < 2) return;
            split.TabIds.Reverse();
            split.Ratios.Reverse();
            SaveSession();
            NotifyChanged();
        }

        public void SeparateSplit()
        {
            var split = ActiveSplit;
            if (split == null) return;
            CurrentSplits.Remove(split);
            SaveSession();
            NotifyChanged();
        }

        public void ExitSplitPane(string tabId)
        {
            if (string.IsNullOrEmpty(tabId)) return;
            var split = CurrentSplits.FirstOrDefault(s => s.TabIds.Contains(tabId));
            if (split == null) return;

            int idx = split.TabIds.IndexOf(tabId);
            split.TabIds.Remove(tabId);

            if (split.TabIds.Count <= 1)
            {
                string remainingId = split.TabIds.FirstOrDefault();
                CurrentSplits.Remove(split);
                if (!string.IsNullOrEmpty(remainingId) && ActiveTab?.Id == tabId)
                {
                    _spaceActiveTabId[ActiveSpaceId] = remainingId;
                    var remainingTab = CurrentTabs.FirstOrDefault(t => t.Id == remainingId);
                    if (remainingTab != null) remainingTab.LastTouchedUtcTicks = DateTime.UtcNow.Ticks;
                }
            }
            else
            {
                split.Ratios = EvenRatios(split.TabIds.Count);
                if (ActiveTab?.Id == tabId)
                {
                    string nextId = split.TabIds[Math.Min(idx, split.TabIds.Count - 1)];
                    _spaceActiveTabId[ActiveSpaceId] = nextId;
                    var nextTab = CurrentTabs.FirstOrDefault(t => t.Id == nextId);
                    if (nextTab != null) nextTab.LastTouchedUtcTicks = DateTime.UtcNow.Ticks;
                }
            }

            SaveSession();
            NotifyChanged();
        }

        public void SetSplitRatios(SplitLayoutModel split, List<double> ratios)
        {
            if (split == null || ratios == null || ratios.Count != split.TabIds.Count) return;
            split.Ratios = ratios;
            SaveSession();
        }

        private static List<double> EvenRatios(int count)
        {
            var list = new List<double>();
            for (int i = 0; i < count; i++) list.Add(1.0 / count);
            return list;
        }

        // MRU, What's Playing, Sleep & Auto-Close
        private void TouchMru(string tabId)
        {
            _mruTabIds.Remove(tabId);
            _mruTabIds.Insert(0, tabId);
        }

        public List<TabModel> GetMruTabs()
        {
            var map = CurrentTabs.ToDictionary(t => t.Id, t => t);
            var ordered = new List<TabModel>();
            foreach (var id in _mruTabIds)
            {
                if (map.TryGetValue(id, out var t))
                {
                    ordered.Add(t);
                    map.Remove(id);
                }
            }
            ordered.AddRange(map.Values);
            return ordered;
        }

        public List<TabModel> GetMediaTabs()
        {
            return AllTabs().Where(t => !t.IsBlank && (t.IsPlayingAudio || t.HasMediaPlayed || t.IsMuted)).ToList();
        }

        public void CheckIdleTabsForSleepAndClose()
        {
            var visibleIds = new HashSet<string>(VisibleStageTabs.Select(t => t.Id));

            // 1. Sleep inactive tabs
            if (Settings.TabSleepMinutes > 0)
            {
                long sleepCutoff = DateTime.UtcNow.AddMinutes(-Settings.TabSleepMinutes).Ticks;
                foreach (var tab in AllTabs())
                {
                    if (visibleIds.Contains(tab.Id)) continue;
                    if (!tab.IsWebInitialized || tab.IsSleeping || tab.KeepAwake || tab.IsPlayingAudio || tab.IsBlank) continue;
                    if (tab.LastTouchedUtcTicks < sleepCutoff)
                    {
                        tab.IsSleeping = true;
                        TabSuspendedRequested?.Invoke(tab);
                    }
                }
            }

            // 2. Auto-close untouched loose/unnamed tabs to Archive
            if (Settings.TabAutoCloseLife != TabLifeMode.Never)
            {
                long closeCutoff = DateTime.UtcNow.AddHours(-(int)Settings.TabAutoCloseLife).Ticks;
                var toArchive = AllTabs()
                    .Where(t => !visibleIds.Contains(t.Id) &&
                                !t.IsPinned &&
                                string.IsNullOrEmpty(t.CustomName) &&
                                string.IsNullOrEmpty(t.GroupId) &&
                                !t.KeepAwake &&
                                !t.IsPlayingAudio &&
                                !t.IsBlank &&
                                t.LastTouchedUtcTicks < closeCutoff)
                    .ToList();

                foreach (var t in toArchive)
                {
                    if (!t.IsPrivate)
                    {
                        ArchivedTabs.Insert(0, new ArchivedTabEntry
                        {
                            Url = t.Url,
                            Title = t.DisplayTitle,
                            SpaceId = t.SpaceId,
                            ArchivedUtcTicks = DateTime.UtcNow.Ticks
                        });
                    }
                    CloseTab(t.Id);
                }
                if (toArchive.Count > 0) SaveArchivedTabs();
            }
        }

        public void RestoreArchivedTab(ArchivedTabEntry entry)
        {
            if (entry == null) return;
            ArchivedTabs.Remove(entry);
            SaveArchivedTabs();
            NewTab(entry.Url, false, true);
        }

        public IEnumerable<TabModel> AllTabs()
        {
            return _spaceTabs.Values.SelectMany(l => l);
        }

        // History & Bookmarks
        public void RecordVisit(TabModel tab, string url, string title)
        {
            if (tab == null || tab.IsPrivate || string.IsNullOrWhiteSpace(url)) return;
            if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                return;

            var existing = History.FirstOrDefault(h => string.Equals(h.Url, url, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                existing.Title = string.IsNullOrWhiteSpace(title) ? existing.Title : title;
                existing.VisitedUtcTicks = DateTime.UtcNow.Ticks;
                existing.VisitCount++;
                History.Remove(existing);
                History.Insert(0, existing);
            }
            else
            {
                History.Insert(0, new HistoryEntry
                {
                    Url = url,
                    Title = string.IsNullOrWhiteSpace(title) ? AddressParser.Pretty(url) : title,
                    VisitedUtcTicks = DateTime.UtcNow.Ticks,
                    VisitCount = 1
                });
            }
            if (History.Count > 5000) History.RemoveRange(5000, History.Count - 5000);
            SaveHistory();
        }

        public void ClearHistory()
        {
            History.Clear();
            SaveHistory();
            NotifyChanged();
        }

        public bool IsBookmarked(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;
            return Bookmarks.Any(b => string.Equals(b.Url, url, StringComparison.OrdinalIgnoreCase));
        }

        public void ToggleBookmark(string url, string title, string folder = "")
        {
            if (string.IsNullOrWhiteSpace(url)) return;
            var existing = Bookmarks.FirstOrDefault(b => string.Equals(b.Url, url, StringComparison.OrdinalIgnoreCase));
            if (existing != null) Bookmarks.Remove(existing);
            else Bookmarks.Insert(0, new BookmarkItem { Url = url, Title = string.IsNullOrWhiteSpace(title) ? AddressParser.Pretty(url) : title, Folder = folder ?? "" });
            SaveBookmarks();
            NotifyChanged();
        }

        public void RemoveBookmark(string bookmarkId)
        {
            Bookmarks.RemoveAll(b => b.Id == bookmarkId);
            SaveBookmarks();
            NotifyChanged();
        }

        public int ImportBookmarksHtml(string htmlPath)
        {
            if (!File.Exists(htmlPath)) return 0;
            string html = File.ReadAllText(htmlPath);
            var rx = new Regex("<A\\s+[^>]*HREF=\"([^\"]+)\"[^>]*>(.*?)</A>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
            int added = 0;
            foreach (Match m in rx.Matches(html))
            {
                string url = System.Net.WebUtility.HtmlDecode(m.Groups[1].Value).Trim();
                string title = System.Net.WebUtility.HtmlDecode(Regex.Replace(m.Groups[2].Value, "<.*?>", "")).Trim();
                if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                    url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                {
                    if (!IsBookmarked(url))
                    {
                        Bookmarks.Add(new BookmarkItem { Url = url, Title = string.IsNullOrEmpty(title) ? url : title });
                        added++;
                    }
                }
            }
            if (added > 0) { SaveBookmarks(); NotifyChanged(); }
            return added;
        }

        // Omnibox instant local suggestions
        public List<SuggestionItem> BuildSuggestions(string query, bool tabsOnly = false)
        {
            string q = (query ?? "").Trim();
            string lower = q.ToLowerInvariant();
            var outList = new List<SuggestionItem>();

            if (!tabsOnly && string.IsNullOrEmpty(q))
            {
                return outList;
            }

            if (!tabsOnly && q.StartsWith(">"))
            {
                string cq = q.Substring(1).Trim().ToLowerInvariant();
                var commands = new (string id, string title, string sub)[]
                {
                    ("view.reader", "Toggle Reading Mode", "Ctrl+Shift+R"),
                    ("view.hide", "Hide Elements on Page", "Ctrl+Shift+H"),
                    ("view.hidden", "Manage Hidden Elements", "Ctrl+Shift+U"),
                    ("view.style", "Edit Site Style (Custom CSS)", "Per-site CSS"),
                    ("view.dusk", "Darken This Site", "Ctrl+Shift+D"),
                    ("view.translate", "Translate Page", "Translate"),
                    ("view.capture", "Capture Page Screenshot", "PNG + Clipboard"),
                    ("view.pip", "Float Video (Picture-in-Picture)", "Ctrl+Shift+P"),
                    ("view.sidebar", "Toggle Sidebar / Top Strip", "Ctrl+Shift+S"),
                    ("view.fold", "Fold / Unfold Sidebar", "Ctrl+S"),
                    ("view.glass", "Toggle Translucent Glass Window", "Windows 11 Acrylic"),
                    ("tabs.split", "Split Current Page", "Ctrl+Alt+N"),
                    ("tabs.pin", "Pin / Unpin Current Tab", "Pin"),
                    ("tabs.private", "New Private Tab", "Ctrl+Shift+N"),
                    ("tabs.playing", "What's Playing (Audio Tabs)", "Media"),
                    ("tabs.archived", "Open Archived Tabs", "Auto-closed"),
                    ("bookmarks.add", "Bookmark This Page", "Ctrl+Shift+B"),
                    ("file.import", "Bring Things Over (Import Browsers)", "Chrome/Edge/Arc/FF"),
                    ("app.passwords", "Open Passwords Vault", "Ctrl+Alt+L"),
                    ("app.extensions", "Open Extensions Hub", "Built-in Tools"),
                    ("app.settings", "Open Settings", "Ctrl+,"),
                    ("view.devtools", "Open Developer Tools", "F12")
                };
                foreach (var c in commands)
                {
                    if (string.IsNullOrEmpty(cq) || c.title.ToLowerInvariant().Contains(cq))
                    {
                        outList.Add(new SuggestionItem { Kind = "command", CommandId = c.id, Title = c.title, Subtitle = c.sub });
                    }
                }
                return outList.Take(10).ToList();
            }

            foreach (var tab in CurrentTabs)
            {
                if (tab.IsBlank) continue;
                string t = tab.DisplayTitle.ToLowerInvariant();
                string u = (tab.Url ?? "").ToLowerInvariant();
                if (string.IsNullOrEmpty(lower) || t.Contains(lower) || u.Contains(lower))
                {
                    outList.Add(new SuggestionItem
                    {
                        Kind = "tab",
                        TabId = tab.Id,
                        Title = tab.DisplayTitle,
                        Subtitle = "Switch to tab · " + AddressParser.Pretty(tab.Url),
                        Url = tab.Url,
                        Score = t.StartsWith(lower) ? 300 : 180
                    });
                }
            }

            if (tabsOnly) return outList.OrderByDescending(x => x.Score).Take(10).ToList();

            foreach (var b in Bookmarks)
            {
                string t = (b.Title ?? "").ToLowerInvariant();
                string u = (b.Url ?? "").ToLowerInvariant();
                if (!string.IsNullOrEmpty(lower) && (t.Contains(lower) || u.Contains(lower)))
                {
                    if (outList.Any(x => string.Equals(x.Url, b.Url, StringComparison.OrdinalIgnoreCase))) continue;
                    outList.Add(new SuggestionItem
                    {
                        Kind = "bookmark",
                        Title = b.Title,
                        Subtitle = "Bookmark · " + AddressParser.Pretty(b.Url),
                        Url = b.Url,
                        Score = t.StartsWith(lower) ? 260 : 160
                    });
                }
            }

            if (!string.IsNullOrEmpty(lower))
            {
                foreach (var h in History)
                {
                    string t = (h.Title ?? "").ToLowerInvariant();
                    string u = (h.Url ?? "").ToLowerInvariant();
                    if (t.Contains(lower) || u.Contains(lower))
                    {
                        if (outList.Any(x => string.Equals(x.Url, h.Url, StringComparison.OrdinalIgnoreCase))) continue;
                        outList.Add(new SuggestionItem
                        {
                            Kind = "history",
                            Title = string.IsNullOrWhiteSpace(h.Title) ? AddressParser.Pretty(h.Url) : h.Title,
                            Subtitle = AddressParser.Pretty(h.Url),
                            Url = h.Url,
                            Score = (u.Contains("://" + lower) || u.Contains("://www." + lower) ? 250 : 120) + Math.Min(40, h.VisitCount * 2)
                        });
                        if (outList.Count >= 12) break;
                    }
                }
            }

            var top = outList.OrderByDescending(x => x.Score).Take(6).ToList();

            if (!string.IsNullOrEmpty(q))
            {
                Uri direct = AddressParser.TryParseAddress(q);
                if (direct != null)
                {
                    top.Insert(0, new SuggestionItem
                    {
                        Kind = "host",
                        Title = AddressParser.Pretty(direct.AbsoluteUri),
                        Subtitle = "Go to address · " + direct.AbsoluteUri,
                        Url = direct.AbsoluteUri
                    });
                }
                else
                {
                    string engineName = SearchEngines.GetTitle(Settings.SearchEngine);
                    string searchUrl = SearchEngines.ResolveNavigationUrl(q, Settings);
                    top.Insert(0, new SuggestionItem
                    {
                        Kind = "search",
                        Title = q,
                        Subtitle = "Search with " + engineName,
                        Url = searchUrl
                    });
                }
            }

            return top.Take(8).ToList();
        }

        public static string BuildDohArguments(AppSettings s)
        {
            if (s == null || s.PrivateDns == PrivateDnsMode.Off) return "";
            string tpl = s.PrivateDns switch
            {
                PrivateDnsMode.Cloudflare => "https://cloudflare-dns.com/dns-query",
                PrivateDnsMode.Quad9 => "https://dns.quad9.net/dns-query",
                PrivateDnsMode.AdGuard => "https://dns.adguard-dns.com/dns-query",
                PrivateDnsMode.Custom => s.CustomDohTemplate ?? "",
                _ => ""
            };
            if (string.IsNullOrWhiteSpace(tpl)) return "";
            return $"--dns-over-https-mode=secure --dns-over-https-templates=\"{tpl.Trim()}\"";
        }

        public static string BuildBrowserArguments(AppSettings settings)
        {
            var args = new List<string>();
            string doh = BuildDohArguments(settings);
            if (!string.IsNullOrEmpty(doh)) args.Add(doh);

            if (settings == null || settings.SmoothScrolling)
                args.Add("--enable-smooth-scrolling");

            if (settings == null || settings.YouTubeEfficiencyMode)
            {
                args.Add("--ignore-gpu-blocklist");
                args.Add("--enable-gpu-rasterization");
                args.Add("--enable-zero-copy");
                args.Add("--enable-features=PlatformHEVCDecoderSupport,CanvasOopRasterization");
            }
            return string.Join(" ", args);
        }

        public void NotifyDownloadsChanged() => DownloadsChanged?.Invoke();
        public void NotifyChanged() => StateChanged?.Invoke();
    }
}
