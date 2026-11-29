using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Xml.Linq;
using Sift.Models;

namespace Sift.Core
{
    /// <summary>
    /// Refreshes Live Pin Folders subscribed to RSS 2.0 or Atom feeds.
    /// </summary>
    public static class LiveFoldersService
    {
        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };

        static LiveFoldersService()
        {
            try { Http.DefaultRequestHeaders.UserAgent.ParseAdd("Sift/1.0"); } catch { }
        }

        public static async Task<List<LiveFeedItem>> FetchFeedAsync(string feedUrl)
        {
            var items = new List<LiveFeedItem>();
            if (string.IsNullOrWhiteSpace(feedUrl)) return items;
            try
            {
                string xml = await Http.GetStringAsync(feedUrl);
                return ParseFeedXml(xml);
            }
            catch
            {
                return items;
            }
        }

        public static List<LiveFeedItem> ParseFeedXml(string xml)
        {
            var list = new List<LiveFeedItem>();
            if (string.IsNullOrWhiteSpace(xml)) return list;
            try
            {
                var doc = XDocument.Parse(xml);
                var root = doc.Root;
                if (root == null) return list;

                // RSS 2.0 <rss><channel><item>
                var rssItems = doc.Descendants().Where(e => e.Name.LocalName == "item").Take(15);
                foreach (var it in rssItems)
                {
                    string title = it.Elements().FirstOrDefault(e => e.Name.LocalName == "title")?.Value?.Trim() ?? "";
                    string link = it.Elements().FirstOrDefault(e => e.Name.LocalName == "link")?.Value?.Trim() ?? "";
                    if (!string.IsNullOrEmpty(link))
                    {
                        list.Add(new LiveFeedItem { Title = string.IsNullOrEmpty(title) ? link : title, Url = link, IsUnread = true });
                    }
                }
                if (list.Count > 0) return list;

                // Atom <feed><entry>
                var atomEntries = doc.Descendants().Where(e => e.Name.LocalName == "entry").Take(15);
                foreach (var entry in atomEntries)
                {
                    string title = entry.Elements().FirstOrDefault(e => e.Name.LocalName == "title")?.Value?.Trim() ?? "";
                    var linkEl = entry.Elements().FirstOrDefault(e =>
                        e.Name.LocalName == "link" && (e.Attribute("rel") == null || e.Attribute("rel").Value == "alternate"))
                        ?? entry.Elements().FirstOrDefault(e => e.Name.LocalName == "link");
                    string link = linkEl?.Attribute("href")?.Value?.Trim() ?? linkEl?.Value?.Trim() ?? "";
                    if (!string.IsNullOrEmpty(link))
                    {
                        list.Add(new LiveFeedItem { Title = string.IsNullOrEmpty(title) ? link : title, Url = link, IsUnread = true });
                    }
                }
            }
            catch { }
            return list;
        }
    }
}
