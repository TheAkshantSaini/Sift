using System;
using System.IO;
using System.Linq;
using Sift.Core;
using Sift.Models;

namespace Sift.Tests
{
    public static class Runner
    {
        private static int _passed;
        private static int _failed;

        private static void Assert(bool cond, string name)
        {
            if (cond)
            {
                _passed++;
            }
            else
            {
                _failed++;
                Console.Error.WriteLine("FAIL: " + name);
            }
        }

        private static void AssertEq<T>(T actual, T expected, string name)
        {
            if (Equals(actual, expected))
            {
                _passed++;
            }
            else
            {
                _failed++;
                Console.Error.WriteLine($"FAIL: {name} (expected '{expected}', got '{actual}')");
            }
        }

        [STAThread]
        public static int Main()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "sift-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            JsonStore.SetTestDataDirectory(tempDir);

            try
            {
                TestAddressParser();
                TestSearchEngines();
                TestCleanLinks();
                TestShieldBlocker();
                TestCurtainHider();
                TestVaultStore();
                TestSiteStyles();
                TestLiveFoldersAndMarkdown();
                TestImporterAndSync();
                TestSearchSuggestionsAndUpdates();
                TestGlassAndMotion();
                TestBrowserManager();
                TestBrowserManagerV2();
                TestExtensionsHub();

                Console.WriteLine($"SiftTests: {_passed} passed, {_failed} failed.");
                return _failed == 0 ? 0 : 1;
            }
            finally
            {
                try { Directory.Delete(tempDir, true); } catch { }
            }
        }

        private static void TestAddressParser()
        {
            AssertEq(AddressParser.TryParseAddress("example.com")?.AbsoluteUri, "https://example.com/", "domain defaults to https");
            AssertEq(AddressParser.TryParseAddress("localhost:3000")?.AbsoluteUri, "http://localhost:3000/", "localhost defaults to http");
            AssertEq(AddressParser.TryParseAddress("192.168.1.50:8080")?.AbsoluteUri, "http://192.168.1.50:8080/", "private IP defaults to http");
            AssertEq(AddressParser.TryParseAddress("http://0.0.0.0:5173")?.AbsoluteUri, "http://localhost:5173/", "0.0.0.0 rewrites to localhost");
            AssertEq(AddressParser.TryParseAddress("printer.local")?.AbsoluteUri, "http://printer.local/", "mDNS .local defaults to http");
            Assert(AddressParser.TryParseAddress("hello world") == null, "plain words return null");
            Assert(AddressParser.TryParseAddress("user@example.com") == null, "email returns null");
            Assert(AddressParser.TryParseAddress("v1.2.3") == null, "version number returns null");
            AssertEq(AddressParser.Editable("https://example.com/"), "example.com", "editable strips https and root slash");
            AssertEq(AddressParser.Editable("http://example.com/"), "http://example.com/", "editable preserves non-local http");

            var rest = AddressParser.GetAtRest("https://gist.github.com/user");
            AssertEq(rest.Kind, SiteSecurityKind.Secure, "https is secure");
            AssertEq(rest.Lead, "gist.", "subdomain lead");
            AssertEq(rest.Name, "github.com", "registrable domain");

            var httpRest = AddressParser.GetAtRest("http://example.com/");
            AssertEq(httpRest.Kind, SiteSecurityKind.NotSecure, "plain http is not secure");
        }

        private static void TestSearchEngines()
        {
            var settings = new AppSettings { SearchEngine = SearchEngineKind.DuckDuckGo };
            AssertEq(SearchEngines.ResolveNavigationUrl("rust lang", settings), "https://duckduckgo.com/?q=rust%20lang", "default engine search");
            AssertEq(SearchEngines.ResolveNavigationUrl("yt lofi beats", settings), "https://www.youtube.com/results?search_query=lofi%20beats", "site shortcut yt");
            AssertEq(SearchEngines.ResolveNavigationUrl("github.com", settings), "https://github.com/", "direct domain over search");

            var custom = new AppSettings { SearchEngine = SearchEngineKind.Custom, CustomSearchTemplate = "kagi.com/search?q={searchTerms}" };
            AssertEq(SearchEngines.ResolveNavigationUrl("test", custom), "https://kagi.com/search?q=test", "custom {searchTerms} template");
        }

        private static void TestCleanLinks()
        {
            string dirty = "https://example.com/post?id=42&utm_source=x&fbclid=abc123";
            AssertEq(CleanLinks.StripTracking(dirty), "https://example.com/post?id=42", "strip tracking params");
            AssertEq(CleanLinks.FormatMarkdownLink("Post [1]", "https://example.com/?gclid=99"), "[Post \\[1\\]](https://example.com/)", "markdown escape");
        }

        private static void TestShieldBlocker()
        {
            var s = new AppSettings { ShieldEnabled = true };
            Assert(ShieldBlocker.ShouldBlockRequest("https://pagead2.googlesyndication.com/pagead/js", "https://news.ycombinator.com/", s), "blocks third-party ad network");
            Assert(!ShieldBlocker.ShouldBlockRequest("https://news.ycombinator.com/app.js", "https://news.ycombinator.com/", s), "never blocks first party");
            Assert(!ShieldBlocker.ShouldBlockRequest("https://static.doubleclick.net/instream/ad_status.js", "https://www.youtube.com/watch?v=1", s), "allows youtube ad_status check");
            Assert(ShieldBlocker.ShouldBlockRequest("https://www.youtube.com/api/stats/ads?v=1", "https://www.youtube.com/watch?v=1", s), "blocks youtube ad stats");

            s.ShieldPausedHosts.Add("news.ycombinator.com");
            Assert(!ShieldBlocker.ShouldBlockRequest("https://pagead2.googlesyndication.com/pagead/js", "https://news.ycombinator.com/", s), "respects paused site");
        }

        private static void TestCurtainHider()
        {
            var curtain = new CurtainHider();
            curtain.Load();
            curtain.Hide("example.com", new VeilRule { Selector = "#cookie-banner", Label = "div#cookie-banner", Note = "400x80" });
            curtain.Hide("example.com", new VeilRule { Selector = ".newsletter", Label = "div.newsletter", Note = "300x200" });
            AssertEq(curtain.GetRules("example.com").Count, 2, "saved two curtain rules");
            string css = curtain.BuildCss("example.com");
            Assert(css.Contains(":is(#cookie-banner):not(#sift-v)"), "css builds high-specificity rule");
            curtain.UndoLast("example.com");
            AssertEq(curtain.GetRules("example.com").Count, 1, "undo removes last");
            curtain.RestoreAll("example.com");
            AssertEq(curtain.GetRules("example.com").Count, 0, "restore all clears host");
        }

        private static void TestVaultStore()
        {
            VaultStore.ResetCache();
            Assert(VaultStore.Save("example.com", "alice@example.com", "s3cr3t!", false), "dpapi save succeeds");
            var matches = VaultStore.KeptForHost("login.example.com", wide: true, allowHttpOnly: false);
            AssertEq(matches.Count, 1, "subdomain matches registrable domain");
            AssertEq(VaultStore.GetSecret("example.com", "alice@example.com"), "s3cr3t!", "dpapi secret round-trip");
            Assert(VaultStore.Remove("example.com", "alice@example.com"), "remove credential");
        }

        private static void TestBrowserManager()
        {
            var mgr = new BrowserManager();
            mgr.Initialize();
            Assert(mgr.Spaces.Count >= 1, "default space exists");

            var t1 = mgr.NewTab("https://example.com/", false, true);
            mgr.PinTab(t1.Id);
            Assert(t1.IsPinned, "pin tab");
            mgr.ToggleBookmark(t1.Url, "Example");
            Assert(mgr.IsBookmarked(t1.Url), "bookmark added");

            var t2 = mgr.NewTab("https://rust-lang.org/", false, true);
            mgr.SplitCurrentTab(t1.Id);
            Assert(mgr.ActiveSplit != null && mgr.ActiveSplit.TabIds.Count == 2, "split view created");

            var offers = mgr.BuildSuggestions("rust");
            Assert(offers.Any(o => o.Kind == "tab" && o.TabId == t2.Id), "omnibox suggests open tab");

            var sp = mgr.CreateSpace("Work", 1, false);
            AssertEq(mgr.ActiveSpaceId, sp.Id, "switched to new space");
            mgr.CloseTab(t2.Id);
            mgr.SwitchSpace(SpaceModel.DefaultId);
            var reopened = mgr.ReopenClosedTab();
            Assert(reopened != null, "reopened closed tab");
        }

        private static void TestSiteStyles()
        {
            var mgr = new SiteStylesManager();
            mgr.Load();
            mgr.SetCss("example.com", "body { background: #f5efe2; }");
            AssertEq(mgr.GetCss("example.com"), "body { background: #f5efe2; }", "site style saved");
            Assert(mgr.GetPrePaintScript().Contains("sift-site-style"), "pre-paint style injector present");

            var mgr2 = new SiteStylesManager();
            mgr2.Load();
            AssertEq(mgr2.GetCss("example.com"), "body { background: #f5efe2; }", "site style persisted across reload");
            mgr2.SetCss("example.com", "");
            AssertEq(mgr2.GetCss("example.com"), "", "clearing removes site style");
        }

        private static void TestLiveFoldersAndMarkdown()
        {
            string rss = @"<rss version=""2.0""><channel><title>Feed</title><item><title>Post One</title><link>https://example.com/1</link></item><item><title>Post Two</title><link>https://example.com/2</link></item></channel></rss>";
            var rssItems = LiveFoldersService.ParseFeedXml(rss);
            AssertEq(rssItems.Count, 2, "parsed 2 RSS items");
            AssertEq(rssItems[0].Url, "https://example.com/1", "RSS item link");

            string atom = @"<feed xmlns=""http://www.w3.org/2005/Atom""><entry><title>Atom Entry</title><link rel=""alternate"" href=""https://atom.example.com/a""/></entry></feed>";
            var atomItems = LiveFoldersService.ParseFeedXml(atom);
            AssertEq(atomItems.Count, 1, "parsed Atom entry");
            AssertEq(atomItems[0].Title, "Atom Entry", "Atom entry title");

            string safeHtml = ReaderMode.ConvertMarkdownToSafeHtml("# Hello <script>bad()</script>\n\nSome **bold** text.");
            Assert(safeHtml.Contains("&lt;script&gt;"), "markdown HTML converter escapes raw script tags");
            Assert(safeHtml.Contains("<strong>bold</strong>"), "markdown converter renders bold tags");
            string mdScript = ReaderMode.GetPresentMarkdownScript("# Hello <script>bad()</script>\n\nSome **bold** text.", true, true);
            Assert(!mdScript.Contains("<script>"), "markdown script never embeds unescaped script tags");
            Assert(mdScript.Contains("Hello"), "markdown reader includes heading");
            Assert(ReaderMode.GetFindAlternateMarkdownScript().Contains("text/markdown") || ReaderMode.GetFindAlternateMarkdownScript().Contains("markdown"), "alternate markdown script looks up markdown link");
        }

        private static void TestImporterAndSync()
        {
            var mgr = new BrowserManager();
            mgr.Initialize();

            string tmpBookmarks = Path.Combine(JsonStore.DataDirectory, "Bookmarks.sample");
            File.WriteAllText(tmpBookmarks, @"{""roots"":{""bookmark_bar"":{""type"":""folder"",""name"":""Bar"",""children"":[{""type"":""url"",""name"":""Rust"",""url"":""https://www.rust-lang.org/""},{""type"":""url"",""name"":""Docs"",""url"":""https://docs.rs/""}]}}}");
            int added = ImporterService.ImportChromiumBookmarks(tmpBookmarks, mgr);
            AssertEq(added, 2, "imported 2 Chromium bookmarks");
            AssertEq(ImporterService.ImportChromiumBookmarks(tmpBookmarks, mgr), 0, "re-import deduplicates bookmarks");

            string syncDir = Path.Combine(Path.GetTempPath(), "sift-sync-" + Guid.NewGuid().ToString("N"));
            try
            {
                mgr.SaveBookmarks();
                mgr.SaveSpaces();
                string pushMsg = FolderSyncService.SyncNow(syncDir);
                Assert(pushMsg.Contains("uploaded"), "folder sync pushes local JSON files");
                Assert(File.Exists(Path.Combine(syncDir, "spaces.json")), "synced spaces.json exists in remote folder");

                string origDir = JsonStore.DataDirectory;
                string targetDir = Path.Combine(Path.GetTempPath(), "sift-target-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(targetDir);
                try
                {
                    JsonStore.SetTestDataDirectory(targetDir);
                    string pullMsg = FolderSyncService.SyncNow(syncDir);
                    Assert(pullMsg.Contains("pulled"), "fresh profile pulls from shared sync folder");
                    Assert(File.Exists(Path.Combine(targetDir, "spaces.json")), "pulled spaces.json locally");
                }
                finally
                {
                    JsonStore.SetTestDataDirectory(origDir);
                    try { Directory.Delete(targetDir, true); } catch { }
                }
            }
            finally
            {
                try { Directory.Delete(syncDir, true); } catch { }
            }
        }

        private static void TestSearchSuggestionsAndUpdates()
        {
            var googleSuggest = SearchEngines.ParseSuggestionsJson(@"[""rust"", [""rust lang"", ""rustup"", ""rust cargo""]]");
            AssertEq(googleSuggest.Count, 3, "parses OpenSearch JSON suggestions");
            AssertEq(googleSuggest[0], "rust lang", "first OpenSearch suggestion");

            var qwantSuggest = SearchEngines.ParseSuggestionsJson(@"{""status"":""success"",""data"":{""items"":[{""value"":""qwant item""}]}}");
            AssertEq(qwantSuggest.Count, 1, "parses Qwant-style suggestion object");
            AssertEq(qwantSuggest[0], "qwant item", "Qwant suggestion value");

            Assert(UpdaterService.CompareVersions("1.0.0", "1.1.0") > 0, "newer version compares positive");
            AssertEq(UpdaterService.CompareVersions("1.1.0", "v1.1.0"), 0, "matching v-prefix compares equal");
            var upd = UpdaterService.ParseReleaseJson(@"{""tag_name"":""v1.2.0"",""html_url"":""https://example.com/releases/1.2.0""}", "1.1.0");
            Assert(upd.Success && upd.UpdateAvailable, "detects available release from JSON feed");
            AssertEq(upd.LatestVersion, "1.2.0", "normalizes release tag");
        }

        private static void TestGlassAndMotion()
        {
            Assert(new AppSettings().GlassWindow, "glassmorphism enabled by default");
            ThemeManager.SetLook(LookMode.Light);
            var lightGlass = ThemeManager.GetChromeBrush(true, 1, glass: true) as System.Windows.Media.SolidColorBrush;
            Assert(lightGlass != null && lightGlass.Color.A < 255, "light glass chrome brush is translucent");
            Assert(ThemeManager.GlassBorderBrush.Color.A > 0 && ThemeManager.GlassBorderBrush.Color.A < 255, "glass hairline border brush is crisp translucent tint");

            var spline = Motion.EaseOutExpoSpline;
            Assert(Math.Abs(spline.ControlPoint1.X - 0.22) < 0.001 && Math.Abs(spline.ControlPoint1.Y - 1.0) < 0.001, "bezier CP1 matches (0.22, 1)");
            Assert(Math.Abs(spline.ControlPoint2.X - 0.36) < 0.001 && Math.Abs(spline.ControlPoint2.Y - 1.0) < 0.001, "bezier CP2 matches (0.36, 1)");

            var dummy = new System.Windows.Controls.Border();
            Motion.SlideFadeIn(dummy, -12, 6, 180);
            Assert(dummy.RenderTransform is System.Windows.Media.TransformGroup, "Motion applies GPU TransformGroup without touching Width/Height");
        }

        private static void TestBrowserManagerV2()
        {
            var badgeTab = new TabModel { Title = "(4) Inbox" };
            AssertEq(badgeTab.UnreadCount, 4, "parses (4) unread count");
            AssertEq(badgeTab.GetMarkLetter("mail.example.com"), "I", "mark letter skips (4) badge prefix");
            AssertEq(new TabModel { Title = "[12] Alerts" }.UnreadCount, 12, "parses [12] unread count");
            AssertEq(new TabModel { Title = "Documentation" }.UnreadCount, 0, "no prefix means 0 unread");

            var dohSettings = new AppSettings { PrivateDns = PrivateDnsMode.Cloudflare, SmoothScrolling = true, YouTubeEfficiencyMode = true };
            string browserArgs = BrowserManager.BuildBrowserArguments(dohSettings);
            Assert(browserArgs.Contains("--dns-over-https-mode=secure"), "DoH mode arg generated");
            Assert(browserArgs.Contains("cloudflare-dns.com/dns-query"), "Cloudflare DoH template generated");
            Assert(browserArgs.Contains("--enable-smooth-scrolling"), "smooth scroll flag included");
            Assert(browserArgs.Contains("PlatformHEVCDecoderSupport"), "YouTube 4K hardware decoder flag included");
            AssertEq(BrowserManager.BuildDohArguments(new AppSettings { PrivateDns = PrivateDnsMode.Off }), "", "DoH off produces empty arg");

            var mgr = new BrowserManager();
            mgr.Initialize();

            // Profiles isolate bookmarks & spaces
            mgr.ToggleBookmark("https://personal.example/", "Personal");
            var work = mgr.CreateProfile("Work");
            AssertEq(mgr.ActiveProfile.Id, work.Id, "switched to Work profile");
            AssertEq(mgr.Bookmarks.Count, 0, "Work profile starts with separate bookmarks");
            mgr.ToggleBookmark("https://linear.app/", "Linear");
            mgr.SwitchProfile(ProfileModel.PersonalId);
            Assert(mgr.Bookmarks.Any(b => b.Url == "https://personal.example/"), "Personal profile retains its own bookmarks");
            Assert(!mgr.Bookmarks.Any(b => b.Url == "https://linear.app/"), "Personal profile does not mix Work bookmarks");

            // Pin folders & per-site zoom
            var pinned = mgr.NewTab("https://docs.example.com/guide", false, true);
            mgr.PinTab(pinned.Id, true);
            var folder = mgr.CreatePinFolder("Docs", "https://docs.example.com/feed.xml");
            mgr.AssignPinToFolder(pinned.Id, folder.Id);
            AssertEq(pinned.PinFolderId, folder.Id, "assigned pinned tab to live folder");

            mgr.SetZoomForHost("https://docs.example.com/other", 1.25);
            Assert(Math.Abs(mgr.GetZoomForUrl("https://docs.example.com/page") - 1.25) < 0.001, "per-host zoom remembered");

            // Auto-sleep & archive idle loose tabs
            var loose = mgr.NewTab("https://article.example.com/long-read", false, false);
            loose.IsWebInitialized = true;
            loose.LastTouchedUtcTicks = DateTime.UtcNow.AddHours(-48).Ticks;
            mgr.Settings.TabSleepMinutes = 30;
            mgr.Settings.TabAutoCloseLife = TabLifeMode.Day;
            mgr.CheckIdleTabsForSleepAndClose();
            Assert(mgr.ArchivedTabs.Any(a => a.Url == "https://article.example.com/long-read"), "idle loose tab archived after TabAutoCloseLife");
            var archEntry = mgr.ArchivedTabs.First(a => a.Url == "https://article.example.com/long-read");
            mgr.RestoreArchivedTab(archEntry);
            Assert(!mgr.ArchivedTabs.Any(a => a.Url == archEntry.Url), "restored tab removed from archive list");
            Assert(mgr.CurrentTabs.Any(t => t.Url == "https://article.example.com/long-read"), "restored tab reopened in space");

            // Exit split pane closes split view for that pane while keeping tabs open
            var splitLeft = mgr.NewTab("https://left.example/", false, true);
            var splitRight = mgr.NewTab("https://right.example/", false, false);
            mgr.SplitCurrentTab(splitRight.Id);
            AssertEq(mgr.VisibleStageTabs.Count, 2, "split view displays both panes");
            AssertEq(mgr.ActiveTab.Id, splitRight.Id, "new split partner becomes active pane");
            mgr.ExitSplitPane(splitRight.Id);
            AssertEq(mgr.VisibleStageTabs.Count, 1, "closing active right split pane exits 2-pane split view");
            AssertEq(mgr.ActiveTab.Id, splitLeft.Id, "closing active split pane switches focus to remaining pane");
            Assert(mgr.CurrentTabs.Any(t => t.Id == splitLeft.Id) && mgr.CurrentTabs.Any(t => t.Id == splitRight.Id), "both tabs remain open after closing split view");

            // Exit non-active split pane keeps the active pane focused
            mgr.SplitCurrentTab(splitRight.Id);
            AssertEq(mgr.VisibleStageTabs.Count, 2, "re-split displays both panes");
            mgr.ExitSplitPane(splitLeft.Id);
            AssertEq(mgr.VisibleStageTabs.Count, 1, "closing inactive left split pane exits split view");
            AssertEq(mgr.ActiveTab.Id, splitRight.Id, "closing inactive split pane preserves active pane focus");
        }

        private static void TestExtensionsHub()
        {
            AssertEq(ExtensionsHub.WorkingAddons.Count, 3, "Addons exposes 3 working addons");
            AssertEq(ExtensionsHub.UpcomingAddons.Count, 5, "Addons lists 5 upcoming addons");
            AssertEq(ExtensionsHub.All.Count, 8, "total catalog count is 8");
            AssertEq(ExtensionsHub.All.Select(e => e.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count(), 8, "all addon IDs are unique");

            Assert(ExtensionsHub.WorkingAddons.Select(e => e.Id).SequenceEqual(new[] { "page-display", "image-lens", "pip-suite" }), "working addons match Page Display, Image Lens & OCR, and PiP Suite");
            Assert(ExtensionsHub.UpcomingAddons.Select(e => e.Id).SequenceEqual(new[] { "immersive-translate", "epub-reader", "keepa", "focus-pomodoro", "notes" }), "upcoming addons list matches expected order");
            Assert(ExtensionsHub.FindById("privacy-guard") == null && ExtensionsHub.FindById("adaptive-color") == null && ExtensionsHub.FindById("video-downloader") == null, "removed addons are excluded");

            var settings = new AppSettings();
            Assert(!ExtensionsHub.HasActiveDisplayOverrides(settings), "default display settings require no override");
            Assert(!ExtensionsHub.BuildNavigationScript(settings).Contains("brightness("), "default nav script skips display filter when unmodified");

            settings.DisplayBrightness = 80;
            settings.DisplayDarkReader = true;
            Assert(ExtensionsHub.HasActiveDisplayOverrides(settings), "modified brightness/dark reader detected as override");
            string dispScript = ExtensionsHub.BuildDisplayScript(settings);
            Assert(dispScript.Contains("var b = 80") && dispScript.Contains("dark = true"), "display script encodes custom brightness & dark reader");
            Assert(ExtensionsHub.BuildNavigationScript(settings).Contains("var b = 80"), "nav script re-applies modified display filter");

            string pipScript = ExtensionsHub.GetPipControlScript(true, 90, 1.5);
            Assert(pipScript.Contains("var togglePip = true") && pipScript.Contains("var rot = 90") && pipScript.Contains("var spd = 1.5"), "PiP Suite script encodes toggle, 90deg rotation & 1.5x speed");

            string ocrDark = ExtensionsHub.GetOcrRegionScript(true);
            string ocrLight = ExtensionsHub.GetOcrRegionScript(false);
            Assert(ocrDark.Contains("rgba(32,32,36") && ocrLight.Contains("rgba(250,250,252"), "OCR overlay respects Dark/Light theme");
        }
    }
}
