using System;
using System.Collections.Generic;

namespace Sift.Models
{
    public enum LookMode
    {
        System = 0,
        Light = 1,
        Dark = 2
    }

    public enum SidebarSide
    {
        Left = 0,
        Right = 1
    }

    public enum SearchEngineKind
    {
        Google = 0,
        DuckDuckGo = 1,
        Bing = 2,
        Ecosia = 3,
        Startpage = 4,
        Kagi = 5,
        Brave = 6,
        Qwant = 7,
        Custom = 8
    }

    public enum NewTabThemeKind
    {
        None = 0,
        WarmPaper = 1,
        SoftMist = 2,
        DuskHorizon = 3,
        SolidColor = 4,
        CustomImage = 5
    }

    public enum TabLifeMode
    {
        Never = 0,
        HalfDay = 12,
        Day = 24,
        Week = 168,
        Month = 720
    }

    public enum PrivateDnsMode
    {
        Off = 0,
        Cloudflare = 1,
        Quad9 = 2,
        AdGuard = 3,
        Custom = 4
    }

    public enum PeekModifierKind
    {
        Shift = 0,
        AltShift = 1,
        CtrlShift = 2
    }

    public sealed class ProfileModel
    {
        public const string PersonalId = "00000000-0000-0000-0000-000000000010";

        public string Id { get; set; } = PersonalId;
        public string Name { get; set; } = "Personal";
        public string Badge { get; set; } = "P";
    }

    public sealed class NavHistoryEntry
    {
        public string Url { get; set; } = "";
        public string Title { get; set; } = "";
    }

    public sealed class TabModel
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Url { get; set; } = "";
        public string Title { get; set; } = "New Tab";
        public string CustomName { get; set; }
        public string PinGlyph { get; set; }
        public string PinHomeUrl { get; set; }
        public string PinId { get; set; }
        public string PinFolderId { get; set; }
        public bool IsPinnedRow { get; set; }
        public string GroupId { get; set; }
        public bool IsMuted { get; set; }
        public bool IsPrivate { get; set; }
        public bool KeepAwake { get; set; }
        public bool OpenedFromLink { get; set; }
        public string SpaceId { get; set; } = SpaceModel.DefaultId;
        public long LastTouchedUtcTicks { get; set; } = DateTime.UtcNow.Ticks;
        public double ZoomFactor { get; set; } = 1.0;

        // Transient runtime state
        public bool IsLoading { get; set; }
        public bool IsPlayingAudio { get; set; }
        public bool HasMediaPlayed { get; set; }
        public bool IsSleeping { get; set; }
        public bool IsWebInitialized { get; set; }
        public bool CanGoBack { get; set; }
        public bool CanGoForward { get; set; }
        public bool IsReaderActive { get; set; }
        public bool IsDuskForced { get; set; }
        public bool IsHidingElements { get; set; }
        public string HoveredStatusUrl { get; set; } = "";
        public string FaviconDataUri { get; set; }
        public List<NavHistoryEntry> NavHistory { get; set; } = new List<NavHistoryEntry>();
        public int NavHistoryIndex { get; set; } = -1;

        public bool IsPinned => !string.IsNullOrEmpty(PinGlyph);
        public bool IsBlank => string.IsNullOrWhiteSpace(Url) || Url == "about:blank";

        public string DisplayTitle
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(CustomName)) return CustomName;
                if (!string.IsNullOrWhiteSpace(Title) && Title != "about:blank") return Title;
                if (!IsBlank) return Url;
                return IsPrivate ? "Private Tab" : "New Tab";
            }
        }

        public int UnreadCount
        {
            get
            {
                string t = Title ?? "";
                if (t.StartsWith("("))
                {
                    int close = t.IndexOf(')');
                    if (close > 1 && close <= 6 && int.TryParse(t.Substring(1, close - 1), out int n) && n > 0)
                        return n;
                }
                if (t.StartsWith("["))
                {
                    int close = t.IndexOf(']');
                    if (close > 1 && close <= 6 && int.TryParse(t.Substring(1, close - 1), out int n) && n > 0)
                        return n;
                }
                return 0;
            }
        }

        public string GetMarkLetter(string fallback = "")
        {
            string title = (Title ?? "").Trim();
            if (UnreadCount > 0)
            {
                int close = title.StartsWith("(") ? title.IndexOf(')') : title.IndexOf(']');
                if (close >= 0 && close + 1 < title.Length)
                    title = title.Substring(close + 1).Trim();
            }

            string source = !string.IsNullOrWhiteSpace(title) && title != "New Tab" && title != "about:blank"
                ? title
                : fallback;
            foreach (char c in source ?? "")
            {
                if (char.IsLetter(c)) return char.ToUpperInvariant(c).ToString();
            }
            foreach (char c in source ?? "")
            {
                if (char.IsLetterOrDigit(c)) return char.ToUpperInvariant(c).ToString();
            }
            return "·";
        }
    }

    public sealed class PinFolderModel
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Title { get; set; } = "Folder";
        public string SpaceId { get; set; } = SpaceModel.DefaultId;
        public bool IsCollapsed { get; set; }
        public string FeedUrl { get; set; } // Non-empty for Live Folders (RSS/Atom)
        public long LastRefreshedUtcTicks { get; set; }
        public List<LiveFeedItem> FeedItems { get; set; } = new List<LiveFeedItem>();
    }

    public sealed class LiveFeedItem
    {
        public string Title { get; set; } = "";
        public string Url { get; set; } = "";
        public bool IsUnread { get; set; } = true;
    }

    public sealed class TabGroupModel
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Title { get; set; } = "Group";
        public string ColorHex { get; set; } = "#3B82F6";
        public bool IsCollapsed { get; set; }
    }

    public sealed class SplitLayoutModel
    {
        public List<string> TabIds { get; set; } = new List<string>();
        public List<double> Ratios { get; set; } = new List<double>();
        public string FocusedTabId { get; set; }
    }

    public sealed class SpaceModel
    {
        public const string DefaultId = "00000000-0000-0000-0000-000000000001";

        public string Id { get; set; } = DefaultId;
        public string Name { get; set; } = "Personal";
        public int ColorIndex { get; set; } = 0;
        public string IconKey { get; set; } = "home";
        public string ProfileId { get; set; } = ProfileModel.PersonalId;
        public bool SharesSignIns { get; set; } = true;
        public string DownloadsFolder { get; set; }
    }

    public sealed class SpaceSessionData
    {
        public string SpaceId { get; set; } = SpaceModel.DefaultId;
        public string ActiveTabId { get; set; }
        public List<TabEntryData> Tabs { get; set; } = new List<TabEntryData>();
        public List<TabGroupModel> Groups { get; set; } = new List<TabGroupModel>();
        public List<PinFolderModel> PinFolders { get; set; } = new List<PinFolderModel>();
        public List<SplitLayoutModel> Splits { get; set; } = new List<SplitLayoutModel>();
    }

    public sealed class TabEntryData
    {
        public string Id { get; set; }
        public string Url { get; set; }
        public string Title { get; set; }
        public string CustomName { get; set; }
        public string PinGlyph { get; set; }
        public string PinHomeUrl { get; set; }
        public string PinId { get; set; }
        public string PinFolderId { get; set; }
        public bool IsPinnedRow { get; set; }
        public string GroupId { get; set; }
        public bool IsMuted { get; set; }
        public bool KeepAwake { get; set; }
        public long LastTouchedUtcTicks { get; set; }
        public double ZoomFactor { get; set; } = 1.0;
    }

    public sealed class ArchivedTabEntry
    {
        public string Url { get; set; } = "";
        public string Title { get; set; } = "";
        public string SpaceId { get; set; } = SpaceModel.DefaultId;
        public long ArchivedUtcTicks { get; set; } = DateTime.UtcNow.Ticks;
    }

    public sealed class BookmarkItem
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Title { get; set; } = "";
        public string Url { get; set; } = "";
        public string Folder { get; set; } = "";
        public long CreatedUtcTicks { get; set; } = DateTime.UtcNow.Ticks;
    }

    public sealed class HistoryEntry
    {
        public string Url { get; set; } = "";
        public string Title { get; set; } = "";
        public long VisitedUtcTicks { get; set; } = DateTime.UtcNow.Ticks;
        public int VisitCount { get; set; } = 1;
    }

    public sealed class VeilRule
    {
        public string Selector { get; set; } = "";
        public string Label { get; set; } = "";
        public string Note { get; set; } = "";
        public long SavedUtcTicks { get; set; } = DateTime.UtcNow.Ticks;
    }

    public sealed class StoredLogin
    {
        public string Host { get; set; } = "";
        public string Username { get; set; } = "";
        public string Password { get; set; } = "";
        public long LastUsedUtcTicks { get; set; } = DateTime.UtcNow.Ticks;
        public bool IsHttpOnly { get; set; }
    }

    public sealed class KeptCredential
    {
        public string Host { get; set; } = "";
        public string Username { get; set; } = "";
        public long LastUsedUtcTicks { get; set; }
        public bool IsHttpOnly { get; set; }
        public string Id => Host + "\u0001" + Username;
    }

    public sealed class DownloadItemModel
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Url { get; set; } = "";
        public string FileName { get; set; } = "";
        public string ResultFilePath { get; set; } = "";
        public long BytesReceived { get; set; }
        public long TotalBytes { get; set; }
        public string State { get; set; } = "InProgress";
        public bool CanResume { get; set; }
        public long StartedUtcTicks { get; set; } = DateTime.UtcNow.Ticks;
    }

    public sealed class SiteSearchShortcut
    {
        public string Keyword { get; set; } = "";
        public string Name { get; set; } = "";
        public string Template { get; set; } = "";
    }

    public sealed class AppSettings
    {
        public string ActiveProfileId { get; set; } = ProfileModel.PersonalId;
        public bool SidebarMode { get; set; } = true;
        public SidebarSide SidebarSide { get; set; } = SidebarSide.Left;
        public double SidebarWidth { get; set; } = 232.0;
        public bool SidebarFolded { get; set; } = false;
        public bool SidebarIconOnly { get; set; } = false;
        public bool CompactTopStrip { get; set; } = false;
        public bool BookmarksBarVisible { get; set; } = false;
        public bool SplitViewEnabled { get; set; } = true;
        public bool SpacesEnabled { get; set; } = true;
        public bool TabGroupsEnabled { get; set; } = true;
        public bool ShowAddressOnTab { get; set; } = true;
        public bool ShowLettersInsteadOfIcons { get; set; } = false;
        public bool CountsOnPins { get; set; } = true;
        public bool GlassWindow { get; set; } = true;
        public LookMode Look { get; set; } = LookMode.System;
        public SearchEngineKind SearchEngine { get; set; } = SearchEngineKind.Google;
        public string CustomSearchTemplate { get; set; } = "";
        public bool SearchSuggestionsEnabled { get; set; } = false;
        public bool ShieldEnabled { get; set; } = true;
        public List<string> ShieldPausedHosts { get; set; } = new List<string>();
        public bool HttpsFirst { get; set; } = true;
        public PrivateDnsMode PrivateDns { get; set; } = PrivateDnsMode.Off;
        public string CustomDohTemplate { get; set; } = "";
        public bool DuskEnabled { get; set; } = false;
        public Dictionary<string, bool> DuskHostOverrides { get; set; } = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        public bool ReaderFollowsTheme { get; set; } = true;
        public int TabSleepMinutes { get; set; } = 30;
        public bool AggressiveMemorySaver { get; set; } = true;
        public TabLifeMode TabAutoCloseLife { get; set; } = TabLifeMode.Never;
        public bool StartFresh { get; set; } = false;
        public bool CommandBarHidesPage { get; set; } = false;
        public bool BackspaceGoesBack { get; set; } = false;
        public bool CtrlZReopensClosedTab { get; set; } = true;
        public bool AutoFloatVideoOnLeave { get; set; } = true;
        public bool SwipeBackClosesTab { get; set; } = true;
        public bool OpenExternalLinksInLittleWindow { get; set; } = false;
        public PeekModifierKind PeekModifier { get; set; } = PeekModifierKind.Shift;
        public bool SmoothScrolling { get; set; } = true;
        public bool YouTubeEfficiencyMode { get; set; } = true;
        public bool RequireWindowsHelloForVault { get; set; } = false;
        public string PreferredTranslateLanguage { get; set; } = "en";
        public List<string> AlwaysTranslateHosts { get; set; } = new List<string>();
        public string SyncFolderPath { get; set; } = "";
        public string UpdateFeedUrl { get; set; } = "";
        public bool AllowCodingAgents { get; set; } = false;
        public NewTabThemeKind NewTabTheme { get; set; } = NewTabThemeKind.None;
        public string NewTabSolidColorHex { get; set; } = "#F5EFE2";
        public string NewTabThemeImagePath { get; set; } = "";
        public string DownloadsDirectory { get; set; } = "";
        public double WindowLeft { get; set; } = double.NaN;
        public double WindowTop { get; set; } = double.NaN;
        public double WindowWidth { get; set; } = 1280;
        public double WindowHeight { get; set; } = 820;
        public bool WindowMaximized { get; set; } = false;
        public List<string> ExtensionPaths { get; set; } = new List<string>();
        public Dictionary<string, bool> ExtensionStates { get; set; } = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        public int DisplayBrightness { get; set; } = 100;
        public int DisplayContrast { get; set; } = 100;
        public int DisplaySaturation { get; set; } = 100;
        public bool DisplayDarkReader { get; set; } = false;
        public List<SiteSearchShortcut> SiteShortcuts { get; set; } = new List<SiteSearchShortcut>
        {
            new SiteSearchShortcut { Keyword = "yt", Name = "YouTube", Template = "https://www.youtube.com/results?search_query=%s" },
            new SiteSearchShortcut { Keyword = "gh", Name = "GitHub", Template = "https://github.com/search?q=%s" },
            new SiteSearchShortcut { Keyword = "w", Name = "Wikipedia", Template = "https://en.wikipedia.org/w/index.php?search=%s" },
            new SiteSearchShortcut { Keyword = "ddg", Name = "DuckDuckGo", Template = "https://duckduckgo.com/?q=%s" },
            new SiteSearchShortcut { Keyword = "g", Name = "Google", Template = "https://www.google.com/search?q=%s" },
            new SiteSearchShortcut { Keyword = "mdn", Name = "MDN", Template = "https://developer.mozilla.org/en-US/search?q=%s" },
            new SiteSearchShortcut { Keyword = "npm", Name = "npm", Template = "https://www.npmjs.com/search?q=%s" },
            new SiteSearchShortcut { Keyword = "r", Name = "Reddit", Template = "https://www.reddit.com/search/?q=%s" }
        };
    }

    public sealed class SuggestionItem
    {
        public string Kind { get; set; } = "search";
        public string Title { get; set; } = "";
        public string Subtitle { get; set; } = "";
        public string Url { get; set; } = "";
        public string TabId { get; set; }
        public string CommandId { get; set; }
        public double Score { get; set; }
    }
}
