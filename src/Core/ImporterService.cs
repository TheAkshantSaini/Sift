using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Sift.Models;

namespace Sift.Core
{
    public sealed class BrowserSourceInfo
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string ProfilePath { get; set; }
        public string Kind { get; set; } // chromium, arc, gecko
    }

    public sealed class ImportSummary
    {
        public int BookmarksAdded { get; set; }
        public int SpacesAdded { get; set; }
        public int PinsAdded { get; set; }
    }

    /// <summary>
    /// "Bring things over": auto-discovers Chrome, Edge, Brave, Arc for Windows,
    /// Dia, Opera, Firefox, and Zen profiles on Windows and imports bookmarks, spaces, and pins.
    /// </summary>
    public static class ImporterService
    {
        public static List<BrowserSourceInfo> DetectInstalledBrowsers()
        {
            var found = new List<BrowserSourceInfo>();
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

            void TryChromium(string id, string name, string relPath)
            {
                string def = Path.Combine(local, relPath, "Default");
                if (Directory.Exists(def))
                    found.Add(new BrowserSourceInfo { Id = id, Name = name, ProfilePath = def, Kind = "chromium" });
            }

            TryChromium("chrome", "Google Chrome", @"Google\Chrome\User Data");
            TryChromium("edge", "Microsoft Edge", @"Microsoft\Edge\User Data");
            TryChromium("brave", "Brave", @"BraveSoftware\Brave-Browser\User Data");
            TryChromium("dia", "Dia", @"Dia\User Data");
            TryChromium("vivaldi", "Vivaldi", @"Vivaldi\User Data");

            string operaPath = Path.Combine(roaming, @"Opera Software\Opera Stable");
            if (Directory.Exists(operaPath))
                found.Add(new BrowserSourceInfo { Id = "opera", Name = "Opera", ProfilePath = operaPath, Kind = "chromium" });

            // Arc for Windows (Store / MSIX or standard LocalAppData)
            string pkgRoot = Path.Combine(local, "Packages");
            if (Directory.Exists(pkgRoot))
            {
                try
                {
                    foreach (var dir in Directory.GetDirectories(pkgRoot, "TheBrowserCompany.Arc_*"))
                    {
                        string arcUserData = Path.Combine(dir, @"LocalCache\Local\Arc\User Data");
                        if (Directory.Exists(arcUserData))
                        {
                            found.Add(new BrowserSourceInfo { Id = "arc", Name = "Arc", ProfilePath = arcUserData, Kind = "arc" });
                            break;
                        }
                    }
                }
                catch { }
            }
            string directArc = Path.Combine(local, @"Arc\User Data");
            if (!found.Any(f => f.Id == "arc") && Directory.Exists(directArc))
                found.Add(new BrowserSourceInfo { Id = "arc", Name = "Arc", ProfilePath = directArc, Kind = "arc" });

            void TryGecko(string id, string name, string relProfiles)
            {
                string root = Path.Combine(roaming, relProfiles);
                if (!Directory.Exists(root)) return;
                try
                {
                    var pdir = Directory.GetDirectories(root)
                        .FirstOrDefault(d => File.Exists(Path.Combine(d, "places.sqlite")) || Directory.Exists(Path.Combine(d, "bookmarkbackups")));
                    if (pdir != null)
                        found.Add(new BrowserSourceInfo { Id = id, Name = name, ProfilePath = pdir, Kind = "gecko" });
                }
                catch { }
            }

            TryGecko("firefox", "Firefox", @"Mozilla\Firefox\Profiles");
            TryGecko("zen", "Zen", @"zen\Profiles");

            return found;
        }

        public static ImportSummary ImportFromBrowser(BrowserSourceInfo src, BrowserManager manager)
        {
            var summary = new ImportSummary();
            if (src == null || manager == null) return summary;

            if (src.Kind == "chromium")
            {
                summary.BookmarksAdded += ImportChromiumBookmarks(Path.Combine(src.ProfilePath, "Bookmarks"), manager);
            }
            else if (src.Kind == "arc")
            {
                string defBookmarks = Path.Combine(src.ProfilePath, "Default", "Bookmarks");
                summary.BookmarksAdded += ImportChromiumBookmarks(defBookmarks, manager);
                string sidebarFile = Path.Combine(Path.GetDirectoryName(src.ProfilePath) ?? src.ProfilePath, "StorableSidebar.json");
                if (!File.Exists(sidebarFile)) sidebarFile = Path.Combine(src.ProfilePath, "StorableSidebar.json");
                if (File.Exists(sidebarFile))
                {
                    ImportArcSidebar(sidebarFile, manager, summary);
                }
            }
            else if (src.Kind == "gecko")
            {
                // Parse JSONlz4/JSON bookmarkbackups if plain JSON exists, or session JSON
                string backupDir = Path.Combine(src.ProfilePath, "bookmarkbackups");
                if (Directory.Exists(backupDir))
                {
                    var jsonFile = Directory.GetFiles(backupDir, "*.json").OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
                    if (jsonFile != null) summary.BookmarksAdded += ImportGeckoJsonBookmarks(jsonFile, manager);
                }
            }

            manager.SaveBookmarks();
            manager.SaveSpaces();
            manager.SaveAllSessions();
            manager.NotifyChanged();
            return summary;
        }

        public static int ImportChromiumBookmarks(string bookmarksFilePath, BrowserManager manager)
        {
            if (!File.Exists(bookmarksFilePath)) return 0;
            int added = 0;
            try
            {
                var root = JsonStore.CreateSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(bookmarksFilePath));
                if (root == null || !root.TryGetValue("roots", out var rootsObj)) return 0;
                var roots = rootsObj as Dictionary<string, object>;
                if (roots == null) return 0;
                foreach (var kv in roots)
                {
                    WalkChromiumBookmarkNode(kv.Value as Dictionary<string, object>, "", manager, ref added);
                }
            }
            catch { }
            return added;
        }

        private static void WalkChromiumBookmarkNode(Dictionary<string, object> node, string folder, BrowserManager manager, ref int added)
        {
            if (node == null) return;
            string type = node.TryGetValue("type", out var t) ? Convert.ToString(t) : "";
            string name = node.TryGetValue("name", out var n) ? Convert.ToString(n) : "";
            if (type == "url")
            {
                string url = node.TryGetValue("url", out var u) ? Convert.ToString(u) : "";
                if (!string.IsNullOrWhiteSpace(url) && !manager.IsBookmarked(url))
                {
                    manager.Bookmarks.Add(new BookmarkItem { Title = string.IsNullOrEmpty(name) ? url : name, Url = url, Folder = folder });
                    added++;
                }
            }
            else if (node.TryGetValue("children", out var chObj) && chObj is System.Collections.ArrayList list)
            {
                string nextFolder = string.IsNullOrEmpty(folder) ? name : (string.IsNullOrEmpty(name) ? folder : folder + "/" + name);
                foreach (var item in list)
                {
                    WalkChromiumBookmarkNode(item as Dictionary<string, object>, nextFolder, manager, ref added);
                }
            }
        }

        private static int ImportGeckoJsonBookmarks(string jsonPath, BrowserManager manager)
        {
            int added = 0;
            try
            {
                var root = JsonStore.CreateSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(jsonPath));
                WalkGeckoNode(root, "", manager, ref added);
            }
            catch { }
            return added;
        }

        private static void WalkGeckoNode(Dictionary<string, object> node, string folder, BrowserManager manager, ref int added)
        {
            if (node == null) return;
            string uri = node.TryGetValue("uri", out var u) ? Convert.ToString(u) : "";
            string title = node.TryGetValue("title", out var t) ? Convert.ToString(t) : "";
            if (!string.IsNullOrEmpty(uri) && uri.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            {
                if (!manager.IsBookmarked(uri))
                {
                    manager.Bookmarks.Add(new BookmarkItem { Title = string.IsNullOrEmpty(title) ? uri : title, Url = uri, Folder = folder });
                    added++;
                }
            }
            if (node.TryGetValue("children", out var ch) && ch is System.Collections.ArrayList list)
            {
                string nextFolder = string.IsNullOrEmpty(title) ? folder : title;
                foreach (var item in list)
                {
                    WalkGeckoNode(item as Dictionary<string, object>, nextFolder, manager, ref added);
                }
            }
        }

        private static void ImportArcSidebar(string sidebarFile, BrowserManager manager, ImportSummary summary)
        {
            try
            {
                var root = JsonStore.CreateSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(sidebarFile));
                if (root == null) return;
                // Extract items map (saved tabs/pins) cleanly from Arc StorableSidebar.json
                if (root.TryGetValue("sidebar", out var sbObj) && sbObj is Dictionary<string, object> sb &&
                    sb.TryGetValue("containers", out var contsObj) && contsObj is System.Collections.ArrayList conts)
                {
                    foreach (var c in conts)
                    {
                        var dict = c as Dictionary<string, object>;
                        if (dict == null) continue;
                        if (dict.TryGetValue("spaces", out var spObj) && spObj is System.Collections.ArrayList spaces)
                        {
                            for (int i = 0; i < spaces.Count - 1; i += 2)
                            {
                                if (spaces[i + 1] is Dictionary<string, object> spDict)
                                {
                                    string spName = spDict.TryGetValue("title", out var tn) ? Convert.ToString(tn) : "Arc Space";
                                    if (!string.IsNullOrWhiteSpace(spName) && !manager.Spaces.Any(s => string.Equals(s.Name, spName, StringComparison.OrdinalIgnoreCase)))
                                    {
                                        manager.CreateSpace(spName, (manager.Spaces.Count % 5) + 1, false);
                                        summary.SpacesAdded++;
                                    }
                                }
                            }
                        }
                        if (dict.TryGetValue("items", out var itemsObj) && itemsObj is System.Collections.ArrayList items)
                        {
                            for (int i = 0; i < items.Count - 1; i += 2)
                            {
                                if (items[i + 1] is Dictionary<string, object> it &&
                                    it.TryGetValue("data", out var dObj) && dObj is Dictionary<string, object> d &&
                                    d.TryGetValue("tab", out var tabObj) && tabObj is Dictionary<string, object> tab)
                                {
                                    string url = tab.TryGetValue("savedURL", out var u) ? Convert.ToString(u) : "";
                                    string title = tab.TryGetValue("savedTitle", out var tt) ? Convert.ToString(tt) : "";
                                    if (!string.IsNullOrWhiteSpace(url) && !manager.IsBookmarked(url))
                                    {
                                        manager.Bookmarks.Add(new BookmarkItem { Title = string.IsNullOrEmpty(title) ? url : title, Url = url, Folder = "Arc" });
                                        summary.BookmarksAdded++;
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch { }
        }
    }
}
