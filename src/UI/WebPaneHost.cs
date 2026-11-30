using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Sift.Core;
using Sift.Models;

namespace Sift.UI
{
    /// <summary>
    /// Hosts lazy WebView2 instances per active TabModel, manages isolated Profile/Space/Private
    /// stores, Private DNS (DoH), 4K hardware acceleration & YouTube efficiency, pre-network ad
    /// blocking, pre-paint Curtain & Site Styles injection, Link Peek, Find, Downloads, and
    /// MemoryUsageTargetLevel efficiency.
    /// </summary>
    public sealed class WebPaneHost
    {
        private static CoreWebView2Environment _sharedEnv;
        private static TaskCompletionSource<bool> _envInitGate = new TaskCompletionSource<bool>();
        private static bool _envInitStarted;

        private readonly BrowserManager _manager;
        private readonly Dictionary<string, WebView2> _views = new Dictionary<string, WebView2>();
        private readonly Dictionary<string, Task<bool>> _initTasks = new Dictionary<string, Task<bool>>();
        private readonly Dictionary<string, BitmapSource> _favicons = new Dictionary<string, BitmapSource>();
        private readonly Dictionary<string, CoreWebView2DownloadOperation> _activeDownloads = new Dictionary<string, CoreWebView2DownloadOperation>();
        private readonly HashSet<string> _httpsFailedHosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> _upgradedFromHttp = new Dictionary<string, string>();

        public Dictionary<string, BitmapSource> FaviconCache => _favicons;

        public event Action<TabModel> TabMetaUpdated;
        public event Action<TabModel> TabStatusUpdated;
        public event Action<string, string, string, bool> PasswordSubmitDetected;
        public event Action<string, bool> PasswordInputFocused;
        public event Action<string, string, string> CurtainElementPicked;
        public event Action CurtainPickerClosed;
        public event Action CurtainUndoRequested;
        public event Action<int, int> FindCountsUpdated;
        public event Action<string> OpenUrlInNewTabRequested;
        public event Action<string, int, int> OpenPopupWindowRequested;
        public event Action<string> PeekLinkRequested;
        public event Func<Key, ModifierKeys, bool> BrowserKeyIntercepted;

        public WebPaneHost(BrowserManager manager)
        {
            _manager = manager;
        }

        public static string BuildBrowserArguments(AppSettings settings)
        {
            return BrowserManager.BuildBrowserArguments(settings);
        }

        private async Task<CoreWebView2Environment> EnsureEnvironmentAsync()
        {
            if (_sharedEnv != null) return _sharedEnv;
            if (!_envInitStarted)
            {
                _envInitStarted = true;
                try
                {
                    string userData = Path.Combine(JsonStore.DataDirectory, "WebView2Data");
                    Directory.CreateDirectory(userData);
                    var opts = new CoreWebView2EnvironmentOptions
                    {
                        IsCustomCrashReportingEnabled = false,
                        EnableTrackingPrevention = true,
                        AreBrowserExtensionsEnabled = true,
                        ScrollBarStyle = CoreWebView2ScrollbarStyle.FluentOverlay,
                        AdditionalBrowserArguments = BuildBrowserArguments(_manager.Settings)
                    };
                    _sharedEnv = await CoreWebView2Environment.CreateAsync(null, userData, opts);
                    _envInitGate.TrySetResult(true);
                }
                catch (Exception ex)
                {
                    _envInitStarted = false;
                    _envInitGate.TrySetException(ex);
                    _envInitGate = new TaskCompletionSource<bool>();
                    throw;
                }
            }
            await _envInitGate.Task;
            return _sharedEnv;
        }

        public static async Task<CoreWebView2Environment> GetSharedEnvironmentAsync(AppSettings settings)
        {
            if (_sharedEnv != null) return _sharedEnv;
            string userData = Path.Combine(JsonStore.DataDirectory, "WebView2Data");
            Directory.CreateDirectory(userData);
            var opts = new CoreWebView2EnvironmentOptions
            {
                IsCustomCrashReportingEnabled = false,
                EnableTrackingPrevention = true,
                ScrollBarStyle = CoreWebView2ScrollbarStyle.FluentOverlay,
                AdditionalBrowserArguments = BuildBrowserArguments(settings)
            };
            _sharedEnv = await CoreWebView2Environment.CreateAsync(null, userData, opts);
            _envInitStarted = true;
            _envInitGate.TrySetResult(true);
            return _sharedEnv;
        }

        public bool TryGetView(string tabId, out WebView2 view) => _views.TryGetValue(tabId, out view);

        /// <summary>
        /// Creates (or retrieves) the WPF WebView2 host control synchronously so it can be parented
        /// into the live visual tree BEFORE EnsureCoreWebView2Async runs (preventing E_ABORT / deadlocks).
        /// </summary>
        public WebView2 GetOrCreateViewControl(TabModel tab)
        {
            if (tab == null) return null;
            if (_views.TryGetValue(tab.Id, out var existing))
            {
                if (existing.CoreWebView2 != null)
                    existing.CoreWebView2.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Normal;
                return existing;
            }

            var wv = new WebView2
            {
                DefaultBackgroundColor = ThemeManager.IsDark
                    ? System.Drawing.Color.FromArgb(255, 28, 28, 28)
                    : System.Drawing.Color.White
            };
            _views[tab.Id] = wv;
            return wv;
        }

        /// <summary>
        /// Single-flight initialization of CoreWebView2 once the WebView2 control is parented in the visual tree.
        /// Returns true if initial navigation to tab.Url was performed here.
        /// </summary>
        public Task<bool> EnsureInitializedAsync(TabModel tab)
        {
            if (tab == null) return Task.FromResult(false);
            if (_views.TryGetValue(tab.Id, out var existing) && existing.CoreWebView2 != null)
            {
                existing.CoreWebView2.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Normal;
                return Task.FromResult(false);
            }
            if (_initTasks.TryGetValue(tab.Id, out var inFlight) && !inFlight.IsCompleted)
            {
                return inFlight;
            }
            var task = InitializeCoreInternalAsync(tab);
            _initTasks[tab.Id] = task;
            return task;
        }

        private async Task<bool> InitializeCoreInternalAsync(TabModel tab)
        {
            try
            {
                var wv = GetOrCreateViewControl(tab);
                if (wv == null) return false;
                if (wv.CoreWebView2 != null) return false;

                var env = await EnsureEnvironmentAsync();
                if (!_views.ContainsKey(tab.Id)) return false;

                var space = _manager.Spaces.Find(s => s.Id == tab.SpaceId) ?? _manager.ActiveSpace;
                string profId = space.ProfileId ?? ProfileModel.PersonalId;

                var ctrlOpts = env.CreateCoreWebView2ControllerOptions();
                ctrlOpts.IsInPrivateModeEnabled = tab.IsPrivate;
                ctrlOpts.ProfileName = tab.IsPrivate
                    ? "Private_" + profId
                    : (space.SharesSignIns || space.Id == SpaceModel.DefaultId ? "Prof_" + profId : "Space_" + space.Id);

                await wv.EnsureCoreWebView2Async(env, ctrlOpts);
                if (!_views.ContainsKey(tab.Id) || wv.CoreWebView2 == null) return false;

                var core = wv.CoreWebView2;
                tab.IsWebInitialized = true;
                tab.IsSleeping = false;

                ConfigureCore(core, wv, tab);
                LoadExtensionFolders(core);

                if (!tab.IsBlank)
                {
                    core.Navigate(tab.Url);
                    return true;
                }
                return false;
            }
            catch (System.Runtime.InteropServices.COMException ex) when ((uint)ex.HResult == 0x80004004)
            {
                // Controller creation aborted due to tab close, detach, or rapid shutdown; clean up cleanly
                _views.Remove(tab.Id);
                tab.IsWebInitialized = false;
                return false;
            }
            catch (ObjectDisposedException)
            {
                _views.Remove(tab.Id);
                tab.IsWebInitialized = false;
                return false;
            }
            finally
            {
                _initTasks.Remove(tab.Id);
            }
        }

        public async Task<WebView2> GetOrCreateViewAsync(TabModel tab)
        {
            var wv = GetOrCreateViewControl(tab);
            if (wv == null) return null;
            await EnsureInitializedAsync(tab);
            return wv;
        }

        private void ConfigureCore(CoreWebView2 core, WebView2 wv, TabModel tab)
        {
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.AreDefaultScriptDialogsEnabled = true;
            core.Settings.IsPasswordAutosaveEnabled = false;
            core.Settings.IsGeneralAutofillEnabled = false;
            core.Settings.AreDevToolsEnabled = true;
            core.Settings.IsSwipeNavigationEnabled = true;
            core.Settings.AreBrowserAcceleratorKeysEnabled = false;

            core.Profile.PreferredTrackingPreventionLevel = CoreWebView2TrackingPreventionLevel.Strict;
            ApplyProfileColorScheme(core);

            core.IsMuted = tab.IsMuted;
            double rememberedZoom = _manager.GetZoomForUrl(tab.Url);
            tab.ZoomFactor = rememberedZoom;
            if (Math.Abs(rememberedZoom - 1.0) > 0.01) wv.ZoomFactor = rememberedZoom;

            // Pre-network ad & tracker filter
            core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
            core.WebResourceRequested += (_, e) =>
            {
                try
                {
                    if (ShieldBlocker.ShouldBlockRequest(e.Request.Uri, tab.Url, _manager.Settings))
                    {
                        e.Response = _sharedEnv.CreateWebResourceResponse(Stream.Null, 204, "No Content", "");
                    }
                }
                catch { }
            };

            _ = InjectStartScriptsAsync(core);

            core.NavigationStarting += (_, e) =>
            {
                // HTTPS-First upgrade for plain http:// external hosts
                if (_manager.Settings.HttpsFirst &&
                    Uri.TryCreate(e.Uri, UriKind.Absolute, out var u) &&
                    u.Scheme.Equals("http", StringComparison.OrdinalIgnoreCase) &&
                    !AddressParser.IsLanOrPrivateHost(u.Host) &&
                    !_httpsFailedHosts.Contains(u.Host))
                {
                    var builder = new UriBuilder(u) { Scheme = "https", Port = u.IsDefaultPort ? 443 : u.Port };
                    string upgraded = builder.Uri.AbsoluteUri;
                    _upgradedFromHttp[tab.Id] = u.AbsoluteUri;
                    e.Cancel = true;
                    core.Navigate(upgraded);
                    return;
                }

                tab.IsLoading = true;
                tab.IsReaderActive = false;
                tab.IsHidingElements = false;
                tab.ThemeColor = "";
                tab.Url = e.Uri;
                TabMetaUpdated?.Invoke(tab);
            };

            core.SourceChanged += (_, __) =>
            {
                tab.Url = core.Source ?? tab.Url;
                tab.CanGoBack = core.CanGoBack;
                tab.CanGoForward = core.CanGoForward;
                double hostZoom = _manager.GetZoomForUrl(tab.Url);
                if (Math.Abs(wv.ZoomFactor - hostZoom) > 0.01)
                {
                    tab.ZoomFactor = hostZoom;
                    wv.ZoomFactor = hostZoom;
                }
                TabMetaUpdated?.Invoke(tab);
            };

            core.NavigationCompleted += async (_, e) =>
            {
                // Graceful fallback to http:// if HTTPS-First upgrade failed with connection/TLS error
                if (!e.IsSuccess && _upgradedFromHttp.TryGetValue(tab.Id, out string origHttp))
                {
                    _upgradedFromHttp.Remove(tab.Id);
                    if (Uri.TryCreate(origHttp, UriKind.Absolute, out var hu))
                    {
                        _httpsFailedHosts.Add(hu.Host);
                        core.Navigate(origHttp);
                        return;
                    }
                }
                _upgradedFromHttp.Remove(tab.Id);

                tab.IsLoading = false;
                tab.CanGoBack = core.CanGoBack;
                tab.CanGoForward = core.CanGoForward;
                tab.Url = core.Source ?? tab.Url;
                if (!string.IsNullOrWhiteSpace(core.DocumentTitle))
                    tab.Title = core.DocumentTitle;

                RecordTabHistory(tab, tab.Url, tab.Title);
                _manager.RecordVisit(tab, tab.Url, tab.Title);
                _manager.SaveSession(tab.SpaceId);

                await RefreshDynamicPageScriptsAsync(core, tab);
                TabMetaUpdated?.Invoke(tab);

                string host = ShieldBlocker.ExtractNormalizedHost(tab.Url);
                if (!string.IsNullOrEmpty(host) &&
                    _manager.Settings.AlwaysTranslateHosts != null &&
                    _manager.Settings.AlwaysTranslateHosts.Exists(h => string.Equals(h, host, StringComparison.OrdinalIgnoreCase)))
                {
                    await TranslateTabAsync(tab);
                }
            };

            core.DocumentTitleChanged += (_, __) =>
            {
                if (!string.IsNullOrWhiteSpace(core.DocumentTitle))
                {
                    tab.Title = core.DocumentTitle;
                    TabMetaUpdated?.Invoke(tab);
                }
            };

            core.IsDocumentPlayingAudioChanged += (_, __) =>
            {
                tab.IsPlayingAudio = core.IsDocumentPlayingAudio;
                if (tab.IsPlayingAudio) tab.HasMediaPlayed = true;
                TabMetaUpdated?.Invoke(tab);
            };

            core.StatusBarTextChanged += (_, __) =>
            {
                tab.HoveredStatusUrl = core.StatusBarText ?? "";
                TabStatusUpdated?.Invoke(tab);
            };

            core.FaviconChanged += async (_, __) =>
            {
                try
                {
                    tab.FaviconDataUri = core.FaviconUri;
                    using (var stream = await core.GetFaviconAsync(CoreWebView2FaviconImageFormat.Png))
                    {
                        if (stream != null && stream.Length > 0)
                        {
                            var bmp = new BitmapImage();
                            bmp.BeginInit();
                            bmp.CacheOption = BitmapCacheOption.OnLoad;
                            bmp.StreamSource = stream;
                            bmp.EndInit();
                            bmp.Freeze();
                            _favicons[tab.Id] = bmp;
                            TabMetaUpdated?.Invoke(tab);
                        }
                    }
                }
                catch { }
            };

            core.NewWindowRequested += (_, e) =>
            {
                e.Handled = true;
                var wf = e.WindowFeatures;
                if (wf != null && wf.HasSize && wf.Width > 0 && wf.Height > 0 && wf.Width < 900)
                {
                    OpenPopupWindowRequested?.Invoke(e.Uri, (int)wf.Width, (int)wf.Height);
                }
                else
                {
                    OpenUrlInNewTabRequested?.Invoke(e.Uri);
                }
            };

            core.DownloadStarting += (_, e) =>
            {
                e.Handled = true;
                var op = e.DownloadOperation;
                string fileName = Path.GetFileName(e.ResultFilePath);
                if (!string.IsNullOrWhiteSpace(_manager.Settings.DownloadsDirectory))
                {
                    try
                    {
                        Directory.CreateDirectory(_manager.Settings.DownloadsDirectory);
                        e.ResultFilePath = Path.Combine(_manager.Settings.DownloadsDirectory, fileName);
                    }
                    catch { }
                }

                var model = new DownloadItemModel
                {
                    Url = op.Uri,
                    FileName = fileName,
                    ResultFilePath = e.ResultFilePath,
                    TotalBytes = op.TotalBytesToReceive.HasValue ? (long)op.TotalBytesToReceive.Value : 0,
                    BytesReceived = op.BytesReceived,
                    State = "InProgress",
                    CanResume = op.CanResume
                };
                _activeDownloads[model.Id] = op;
                _manager.Downloads.Insert(0, model);
                _manager.NotifyDownloadsChanged();

                op.BytesReceivedChanged += (__, ___) =>
                {
                    model.BytesReceived = op.BytesReceived;
                    model.TotalBytes = op.TotalBytesToReceive.HasValue ? (long)op.TotalBytesToReceive.Value : model.TotalBytes;
                    model.CanResume = op.CanResume;
                    _manager.NotifyDownloadsChanged();
                };
                op.StateChanged += (__, ___) =>
                {
                    model.State = op.State.ToString();
                    model.CanResume = op.CanResume;
                    if (op.State != CoreWebView2DownloadState.InProgress) model.BytesReceived = op.BytesReceived;
                    _manager.NotifyDownloadsChanged();
                };
            };

            core.WebMessageReceived += (_, e) => HandleWebMessage(tab, e.WebMessageAsJson);

            wv.PreviewKeyDown += (_, e) =>
            {
                var key = e.Key == Key.System ? e.SystemKey : e.Key;
                if (BrowserKeyIntercepted != null && BrowserKeyIntercepted(key, Keyboard.Modifiers))
                {
                    e.Handled = true;
                }
            };

            core.Find.MatchCountChanged += (_, __) => FindCountsUpdated?.Invoke(core.Find.ActiveMatchIndex, core.Find.MatchCount);
            core.Find.ActiveMatchIndexChanged += (_, __) => FindCountsUpdated?.Invoke(core.Find.ActiveMatchIndex, core.Find.MatchCount);
        }

        private static void RecordTabHistory(TabModel tab, string url, string title)
        {
            if (string.IsNullOrWhiteSpace(url) || url == "about:blank") return;
            var last = tab.NavHistory.Count > 0 ? tab.NavHistory[tab.NavHistory.Count - 1] : null;
            if (last != null && string.Equals(last.Url, url, StringComparison.OrdinalIgnoreCase))
            {
                last.Title = string.IsNullOrWhiteSpace(title) ? last.Title : title;
                return;
            }
            tab.NavHistory.Add(new NavHistoryEntry { Url = url, Title = string.IsNullOrWhiteSpace(title) ? url : title });
            if (tab.NavHistory.Count > 30) tab.NavHistory.RemoveAt(0);
            tab.NavHistoryIndex = tab.NavHistory.Count - 1;
        }

        private async Task InjectStartScriptsAsync(CoreWebView2 core)
        {
            await core.AddScriptToExecuteOnDocumentCreatedAsync(ShieldBlocker.GetDocumentStartScript());
            await core.AddScriptToExecuteOnDocumentCreatedAsync(_manager.Curtain.GetPrePaintScript());
            await core.AddScriptToExecuteOnDocumentCreatedAsync(_manager.SiteStyles.GetPrePaintScript());
            await core.AddScriptToExecuteOnDocumentCreatedAsync(PageHelpers.CredentialBridgeScript);
            await core.AddScriptToExecuteOnDocumentCreatedAsync(PageHelpers.GetPeekScript(_manager.Settings.PeekModifier));
        }

        private async void LoadExtensionFolders(CoreWebView2 core)
        {
            if (_manager.Settings.ExtensionPaths == null || _manager.Settings.ExtensionPaths.Count == 0) return;
            try
            {
                var existing = await core.Profile.GetBrowserExtensionsAsync();
                foreach (var folder in _manager.Settings.ExtensionPaths)
                {
                    if (!Directory.Exists(folder)) continue;
                    bool alreadyLoaded = false;
                    foreach (var ext in existing)
                    {
                        if (string.Equals(ext.Name, Path.GetFileName(folder), StringComparison.OrdinalIgnoreCase))
                        {
                            alreadyLoaded = true;
                            break;
                        }
                    }
                    if (!alreadyLoaded) await core.Profile.AddBrowserExtensionAsync(folder);
                }
            }
            catch { }
        }

        public async Task RefreshDynamicPageScriptsAsync(CoreWebView2 core, TabModel tab)
        {
            if (core == null || tab == null) return;
            try
            {
                bool shieldOn = ShieldBlocker.IsActiveForPage(tab.Url, _manager.Settings);
                await core.ExecuteScriptAsync($"window.__siftSetShield && window.__siftSetShield({(shieldOn ? "true" : "false")});");

                string host = CurtainHider.NormalizeHost(tab.Url);
                string curtainCss = _manager.Curtain.BuildCss(host);
                await core.ExecuteScriptAsync($"window.__siftApplyCurtainCss && window.__siftApplyCurtainCss({ShieldBlocker.ToJsString(curtainCss)});");

                string siteCss = _manager.SiteStyles.GetCss(host);
                await core.ExecuteScriptAsync($"window.__siftApplySiteStyle && window.__siftApplySiteStyle({ShieldBlocker.ToJsString(siteCss)});");

                bool duskOn = DuskMode.ShouldApply(tab.Url, tab.IsDuskForced, _manager.Settings, ThemeManager.IsDark);
                await core.ExecuteScriptAsync(DuskMode.GetApplyScript(duskOn, tab.IsDuskForced));

                await core.ExecuteScriptAsync(PageHelpers.GetYouTubeEfficiencyScript(_manager.Settings.YouTubeEfficiencyMode));

                string extScript = ExtensionsHub.BuildNavigationScript(_manager.Settings);
                if (!string.IsNullOrEmpty(extScript))
                    await core.ExecuteScriptAsync(extScript);
            }
            catch { }
        }

        public async Task ApplyExtensionToggleAsync(TabModel activeTab, ExtensionsHub.ExtensionDef ext, bool enabled)
        {
            if (ext == null) return;
            string script = enabled ? ext.EnableScript : ext.DisableScript;
            if (string.IsNullOrEmpty(script)) return;

            if (ext.RunOnNavigate || !enabled)
            {
                foreach (var wv in new List<WebView2>(_views.Values))
                {
                    var core = wv.CoreWebView2;
                    if (core == null) continue;
                    try { await core.ExecuteScriptAsync(script); } catch { }
                }
            }
            else if (activeTab != null && !activeTab.IsBlank && _views.TryGetValue(activeTab.Id, out var wv) && wv.CoreWebView2 != null)
            {
                try { await wv.CoreWebView2.ExecuteScriptAsync(script); } catch { }
            }

            if (!enabled && ext.Id == "adaptive-color")
            {
                foreach (var tab in _manager.CurrentTabs)
                    tab.ThemeColor = "";
            }
        }

        public async Task RunExtensionLauncherAsync(TabModel tab, ExtensionsHub.ExtensionDef ext)
        {
            if (tab == null || tab.IsBlank || ext == null) return;
            if (_views.TryGetValue(tab.Id, out var wv) && wv.CoreWebView2 != null)
            {
                try { await wv.CoreWebView2.ExecuteScriptAsync(ext.EnableScript); } catch { }
            }
        }

        public async Task TranslateTabAsync(TabModel tab)
        {
            if (tab == null || tab.IsBlank || !_views.TryGetValue(tab.Id, out var wv) || wv.CoreWebView2 == null) return;
            try
            {
                string raw = await wv.CoreWebView2.ExecuteScriptAsync(TranslateService.ExtractPageChunksScript());
                string inner = JsonStore.CreateSerializer().Deserialize<string>(raw);
                var data = JsonStore.CreateSerializer().Deserialize<Dictionary<string, object>>(inner);
                if (data == null) return;
                if (data.TryGetValue("restored", out var rest) && Convert.ToBoolean(rest)) return;
                if (data.TryGetValue("texts", out var textsObj) && textsObj is System.Collections.ArrayList arr)
                {
                    var list = new List<string>();
                    foreach (var it in arr) list.Add(Convert.ToString(it));
                    var translated = await TranslateService.TranslateBatchAsync(list, _manager.Settings.PreferredTranslateLanguage);
                    await wv.CoreWebView2.ExecuteScriptAsync(TranslateService.ApplyTranslationsScript(translated));
                }
            }
            catch { }
        }

        public async Task<string> CapturePagePngAsync(TabModel tab)
        {
            if (tab == null || tab.IsBlank || !_views.TryGetValue(tab.Id, out var wv) || wv.CoreWebView2 == null) return null;
            try
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
                    "Sift Captures");
                Directory.CreateDirectory(dir);
                string file = Path.Combine(dir, $"Sift-{DateTime.Now:yyyyMMdd-HHmmss}.png");
                using (var ms = new MemoryStream())
                {
                    await wv.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, ms);
                    File.WriteAllBytes(file, ms.ToArray());
                    ms.Position = 0;
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.StreamSource = ms;
                    bmp.EndInit();
                    bmp.Freeze();
                    Clipboard.SetImage(bmp);
                }
                return file;
            }
            catch
            {
                return null;
            }
        }

        public void SetBackgroundMemoryMode(HashSet<string> visibleTabIds)
        {
            if (!_manager.Settings.AggressiveMemorySaver) return;
            foreach (var kv in _views)
            {
                var core = kv.Value.CoreWebView2;
                if (core == null) continue;
                bool visible = visibleTabIds.Contains(kv.Key);
                try
                {
                    core.MemoryUsageTargetLevel = visible
                        ? CoreWebView2MemoryUsageTargetLevel.Normal
                        : CoreWebView2MemoryUsageTargetLevel.Low;
                }
                catch { }
            }
        }

        public async void AutoFloatPipIfPlaying(TabModel leavingTab)
        {
            if (!_manager.Settings.AutoFloatVideoOnLeave || leavingTab == null) return;
            if (!leavingTab.IsPlayingAudio) return;
            if (_views.TryGetValue(leavingTab.Id, out var wv) && wv.CoreWebView2 != null)
            {
                try { await wv.CoreWebView2.ExecuteScriptAsync(PageHelpers.EnterPipIfPlayingScript); } catch { }
            }
        }

        public async void ToggleMediaInTab(TabModel tab)
        {
            if (tab == null || !_views.TryGetValue(tab.Id, out var wv) || wv.CoreWebView2 == null) return;
            try { await wv.CoreWebView2.ExecuteScriptAsync(PageHelpers.ToggleMediaPlaybackScript); } catch { }
        }

        public async Task<string> ExtractPlainTextAsync(string tabId)
        {
            if (string.IsNullOrEmpty(tabId) || !_views.TryGetValue(tabId, out var wv) || wv.CoreWebView2 == null) return "";
            try
            {
                string raw = await wv.CoreWebView2.ExecuteScriptAsync("document.body ? document.body.innerText : ''");
                return JsonStore.CreateSerializer().Deserialize<string>(raw) ?? "";
            }
            catch { return ""; }
        }

        private void HandleWebMessage(TabModel tab, string json)
        {
            try
            {
                var dict = JsonStore.CreateSerializer().Deserialize<Dictionary<string, object>>(json);
                if (dict == null || !dict.TryGetValue("type", out var typeObj)) return;
                string type = Convert.ToString(typeObj);

                if (type == "curtain-hide")
                {
                    string sel = dict.TryGetValue("selector", out var s) ? Convert.ToString(s) : "";
                    string lbl = dict.TryGetValue("label", out var l) ? Convert.ToString(l) : sel;
                    string note = dict.TryGetValue("note", out var n) ? Convert.ToString(n) : "";
                    CurtainElementPicked?.Invoke(sel, lbl, note);
                }
                else if (type == "curtain-done")
                {
                    tab.IsHidingElements = false;
                    CurtainPickerClosed?.Invoke();
                }
                else if (type == "curtain-undo")
                {
                    CurtainUndoRequested?.Invoke();
                }
                else if (type == "peek-link")
                {
                    string url = dict.TryGetValue("url", out var u) ? Convert.ToString(u) : "";
                    if (!string.IsNullOrEmpty(url)) PeekLinkRequested?.Invoke(url);
                }
                else if (type == "vault-submit")
                {
                    string host = dict.TryGetValue("host", out var h) ? Convert.ToString(h) : "";
                    string user = dict.TryGetValue("username", out var u) ? Convert.ToString(u) : "";
                    string pass = dict.TryGetValue("password", out var p) ? Convert.ToString(p) : "";
                    bool isHttp = dict.TryGetValue("isHttp", out var ih) && Convert.ToBoolean(ih);
                    PasswordSubmitDetected?.Invoke(host, user, pass, isHttp);
                }
                else if (type == "vault-focus")
                {
                    string host = dict.TryGetValue("host", out var h) ? Convert.ToString(h) : "";
                    bool isHttp = dict.TryGetValue("isHttp", out var ih) && Convert.ToBoolean(ih);
                    PasswordInputFocused?.Invoke(host, isHttp);
                }
                else if (type == "adaptive-color")
                {
                    string color = dict.TryGetValue("color", out var c) ? Convert.ToString(c) : "";
                    tab.ThemeColor = color ?? "";
                    TabMetaUpdated?.Invoke(tab);
                }
            }
            catch { }
        }

        public void ApplyThemeToAll()
        {
            foreach (var kv in _views)
            {
                var wv = kv.Value;
                wv.DefaultBackgroundColor = ThemeManager.IsDark
                    ? System.Drawing.Color.FromArgb(255, 28, 28, 28)
                    : System.Drawing.Color.White;
                if (wv.CoreWebView2 != null)
                {
                    ApplyProfileColorScheme(wv.CoreWebView2);
                    var tab = _manager.CurrentTabs.Find(t => t.Id == kv.Key);
                    if (tab != null) _ = RefreshDynamicPageScriptsAsync(wv.CoreWebView2, tab);
                }
            }
        }

        private static void ApplyProfileColorScheme(CoreWebView2 core)
        {
            core.Profile.PreferredColorScheme = ThemeManager.IsDark
                ? CoreWebView2PreferredColorScheme.Dark
                : CoreWebView2PreferredColorScheme.Light;
        }

        public async void SuspendTab(TabModel tab)
        {
            if (tab == null || !_views.TryGetValue(tab.Id, out var wv) || wv.CoreWebView2 == null) return;
            try
            {
                wv.CoreWebView2.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low;
                await wv.CoreWebView2.TrySuspendAsync();
            }
            catch { }
        }

        public void DisposeTab(TabModel tab)
        {
            if (tab == null) return;
            _initTasks.Remove(tab.Id);
            if (_views.TryGetValue(tab.Id, out var wv))
            {
                _views.Remove(tab.Id);
                try { wv.Dispose(); } catch { }
            }
            _favicons.Remove(tab.Id);
        }

        public void DisposeAll()
        {
            _initTasks.Clear();
            foreach (var kv in _views)
            {
                try { kv.Value.Dispose(); } catch { }
            }
            _views.Clear();
            _favicons.Clear();
            _activeDownloads.Clear();
        }

        public void ApplyRoundedClip(WebView2 wv, Window ownerWindow, bool rounded)
        {
            if (wv == null) return;
            try
            {
                var dpi = VisualTreeHelper.GetDpi(ownerWindow);
                int w = (int)Math.Round(wv.ActualWidth * dpi.DpiScaleX);
                int h = (int)Math.Round(wv.ActualHeight * dpi.DpiScaleY);
                int r = rounded ? (int)Math.Round(Metrics.CardRadius * dpi.DpiScaleX) : 0;
                IntPtr child = GetWindow(wv.Handle, 5);
                if (wv.Handle != IntPtr.Zero) ThemeManager.ApplyRoundedHwndClip(wv.Handle, w, h, r);
                if (child != IntPtr.Zero) ThemeManager.ApplyRoundedHwndClip(child, w, h, r);
            }
            catch { }
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

        public void PauseDownload(string id) { if (_activeDownloads.TryGetValue(id, out var op)) op.Pause(); }
        public void ResumeDownload(string id) { if (_activeDownloads.TryGetValue(id, out var op) && op.CanResume) op.Resume(); }
        public void CancelDownload(string id) { if (_activeDownloads.TryGetValue(id, out var op)) op.Cancel(); }

        public async Task StartFindAsync(TabModel tab, string query)
        {
            if (tab == null || !_views.TryGetValue(tab.Id, out var wv) || wv.CoreWebView2 == null) return;
            if (string.IsNullOrEmpty(query))
            {
                wv.CoreWebView2.Find.Stop();
                FindCountsUpdated?.Invoke(0, 0);
                return;
            }
            var env = await EnsureEnvironmentAsync();
            var opts = env.CreateFindOptions();
            opts.FindTerm = query;
            opts.SuppressDefaultFindDialog = true;
            opts.ShouldHighlightAllMatches = true;
            await wv.CoreWebView2.Find.StartAsync(opts);
        }

        public void FindNext(TabModel tab, bool forward)
        {
            if (tab == null || !_views.TryGetValue(tab.Id, out var wv) || wv.CoreWebView2 == null) return;
            if (forward) wv.CoreWebView2.Find.FindNext();
            else wv.CoreWebView2.Find.FindPrevious();
        }

        public void StopFind(TabModel tab)
        {
            if (tab == null || !_views.TryGetValue(tab.Id, out var wv) || wv.CoreWebView2 == null) return;
            wv.CoreWebView2.Find.Stop();
        }
    }
}
