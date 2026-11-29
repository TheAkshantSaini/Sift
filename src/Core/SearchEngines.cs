using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Sift.Models;

namespace Sift.Core
{
    /// <summary>
    /// Search engines, custom templates (%s or {searchTerms}), and site search shortcuts.
    /// </summary>
    public static class SearchEngines
    {
        public static string GetTitle(SearchEngineKind kind)
        {
            switch (kind)
            {
                case SearchEngineKind.Google: return "Google";
                case SearchEngineKind.DuckDuckGo: return "DuckDuckGo";
                case SearchEngineKind.Bing: return "Bing";
                case SearchEngineKind.Ecosia: return "Ecosia";
                case SearchEngineKind.Startpage: return "Startpage";
                case SearchEngineKind.Kagi: return "Kagi";
                case SearchEngineKind.Brave: return "Brave Search";
                case SearchEngineKind.Qwant: return "Qwant";
                case SearchEngineKind.Custom: return "Custom";
                default: return "Google";
            }
        }

        public static string GetTemplate(SearchEngineKind kind, string customTemplate)
        {
            switch (kind)
            {
                case SearchEngineKind.Google: return "https://www.google.com/search?q=%s";
                case SearchEngineKind.DuckDuckGo: return "https://duckduckgo.com/?q=%s";
                case SearchEngineKind.Bing: return "https://www.bing.com/search?q=%s";
                case SearchEngineKind.Ecosia: return "https://www.ecosia.org/search?q=%s";
                case SearchEngineKind.Startpage: return "https://www.startpage.com/sp/search?query=%s";
                case SearchEngineKind.Kagi: return "https://kagi.com/search?q=%s";
                case SearchEngineKind.Brave: return "https://search.brave.com/search?q=%s";
                case SearchEngineKind.Qwant: return "https://www.qwant.com/?q=%s";
                case SearchEngineKind.Custom:
                    string normalized = NormalizeTemplate(customTemplate);
                    return IsValidTemplate(normalized) ? normalized : "https://www.google.com/search?q=%s";
                default:
                    return "https://www.google.com/search?q=%s";
            }
        }

        public static string NormalizeTemplate(string template)
        {
            if (string.IsNullOrWhiteSpace(template)) return "";
            string text = template.Trim().Replace("{searchTerms}", "%s");
            if (!text.Contains("://")) text = "https://" + text;
            return text;
        }

        public static bool IsValidTemplate(string template)
        {
            if (string.IsNullOrWhiteSpace(template) || !template.Contains("%s")) return false;
            Uri a, b;
            if (!Uri.TryCreate(template.Replace("%s", "a"), UriKind.Absolute, out a)) return false;
            if (!Uri.TryCreate(template.Replace("%s", "b"), UriKind.Absolute, out b)) return false;
            string scheme = a.Scheme.ToLowerInvariant();
            return (scheme == "http" || scheme == "https") &&
                   !string.IsNullOrEmpty(a.Host) &&
                   string.Equals(a.Host, b.Host, StringComparison.OrdinalIgnoreCase);
        }

        public static string BuildSearchUrl(string query, string template)
        {
            string trimmed = (query ?? "").Trim();
            if (string.IsNullOrEmpty(trimmed)) return null;
            string escaped = Uri.EscapeDataString(trimmed);
            return template.Replace("%s", escaped);
        }

        /// <summary>
        /// Resolves raw omnibox text into either a site-shortcut search, direct URL, or default engine search.
        /// </summary>
        public static string ResolveNavigationUrl(string rawInput, AppSettings settings, SiteSearchShortcut lockedSite = null)
        {
            string text = (rawInput ?? "").Trim();
            if (string.IsNullOrEmpty(text)) return null;

            if (lockedSite != null)
            {
                return BuildSearchUrl(text, lockedSite.Template);
            }

            // Check site search shortcut prefix e.g. "yt lo-fi"
            int spaceIdx = text.IndexOf(' ');
            if (spaceIdx > 0 && settings?.SiteShortcuts != null)
            {
                string kw = text.Substring(0, spaceIdx).Trim();
                string rest = text.Substring(spaceIdx + 1).Trim();
                if (!string.IsNullOrEmpty(rest))
                {
                    var match = settings.SiteShortcuts.FirstOrDefault(s =>
                        string.Equals(s.Keyword, kw, StringComparison.OrdinalIgnoreCase));
                    if (match != null)
                    {
                        return BuildSearchUrl(rest, match.Template);
                    }
                }
            }

            Uri address = AddressParser.TryParseAddress(text);
            if (address != null)
            {
                return address.AbsoluteUri;
            }

            string tpl = GetTemplate(settings?.SearchEngine ?? SearchEngineKind.Google, settings?.CustomSearchTemplate);
            return BuildSearchUrl(text, tpl);
        }

        private static readonly HttpClient SuggestHttp = new HttpClient
        {
            Timeout = TimeSpan.FromMilliseconds(1800)
        };

        public static string GetSuggestTemplate(SearchEngineKind kind)
        {
            switch (kind)
            {
                case SearchEngineKind.Google:
                    return "https://suggestqueries.google.com/complete/search?client=firefox&q=%s";
                case SearchEngineKind.DuckDuckGo:
                    return "https://duckduckgo.com/ac/?q=%s&type=list";
                case SearchEngineKind.Bing:
                    return "https://api.bing.com/osjson.aspx?query=%s";
                case SearchEngineKind.Ecosia:
                    return "https://ac.ecosia.org/autocomplete?q=%s&type=list";
                case SearchEngineKind.Brave:
                    return "https://search.brave.com/api/suggest?q=%s";
                case SearchEngineKind.Qwant:
                    return "https://api.qwant.com/v3/suggest?q=%s";
                default:
                    return "";
            }
        }

        /// <summary>
        /// Parses standard OpenSearch JSON (["query", ["s1", ...]]) or Qwant-style suggestion envelopes.
        /// </summary>
        public static List<string> ParseSuggestionsJson(string json)
        {
            var results = new List<string>();
            if (string.IsNullOrWhiteSpace(json)) return results;

            try
            {
                var ser = new JavaScriptSerializer();
                object parsed = ser.DeserializeObject(json);

                var arr = parsed as object[];
                if (arr != null && arr.Length >= 2)
                {
                    var items = arr[1] as object[];
                    if (items != null)
                    {
                        foreach (var item in items)
                        {
                            string text = item as string;
                            if (!string.IsNullOrWhiteSpace(text))
                            {
                                results.Add(text.Trim());
                                if (results.Count >= 6) break;
                            }
                        }
                        return results;
                    }
                }

                var dict = parsed as Dictionary<string, object>;
                if (dict != null && dict.ContainsKey("data"))
                {
                    var data = dict["data"] as Dictionary<string, object>;
                    var items = data != null && data.ContainsKey("items") ? data["items"] as object[] : null;
                    if (items != null)
                    {
                        foreach (var obj in items)
                        {
                            var row = obj as Dictionary<string, object>;
                            if (row != null && row.ContainsKey("value") && row["value"] != null)
                            {
                                string text = row["value"].ToString().Trim();
                                if (!string.IsNullOrEmpty(text)) results.Add(text);
                                if (results.Count >= 6) break;
                            }
                        }
                    }
                }
            }
            catch
            {
            }

            return results;
        }

        public static async Task<List<string>> FetchSuggestionsAsync(string query, AppSettings settings, CancellationToken ct)
        {
            var empty = new List<string>();
            if (settings == null || !settings.SearchSuggestionsEnabled) return empty;

            string q = (query ?? "").Trim();
            if (q.Length < 2 || q.StartsWith(">")) return empty;
            if (AddressParser.TryParseAddress(q) != null) return empty;

            string tpl = GetSuggestTemplate(settings.SearchEngine);
            if (string.IsNullOrEmpty(tpl)) return empty;

            string url = tpl.Replace("%s", Uri.EscapeDataString(q));
            try
            {
                using (var resp = await SuggestHttp.GetAsync(url, ct).ConfigureAwait(false))
                {
                    if (!resp.IsSuccessStatusCode) return empty;
                    string body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                    return ParseSuggestionsJson(body);
                }
            }
            catch
            {
                return empty;
            }
        }
    }
}
