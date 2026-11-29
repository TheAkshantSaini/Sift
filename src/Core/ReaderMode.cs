using System;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Sift.Core
{
    /// <summary>
    /// Distraction-free Reading Mode using Search's prose-density vs link-ratio scoring
    /// heuristic plus support for a site's own Markdown twin (<link rel="alternate" type="text/markdown">).
    /// </summary>
    public static class ReaderMode
    {
        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(6) };

        public static async Task<string> TryFetchMarkdownTwinAsync(string pageUrl, string alternateLinkHref)
        {
            try
            {
                string target = alternateLinkHref;
                if (string.IsNullOrWhiteSpace(target) && !string.IsNullOrWhiteSpace(pageUrl))
                {
                    var req = new HttpRequestMessage(HttpMethod.Get, pageUrl);
                    req.Headers.TryAddWithoutValidation("Accept", "text/markdown");
                    var resp = await Http.SendAsync(req);
                    if (resp.IsSuccessStatusCode &&
                        resp.Content.Headers.ContentType?.MediaType?.Contains("markdown") == true)
                    {
                        return await resp.Content.ReadAsStringAsync();
                    }
                    return null;
                }
                if (!string.IsNullOrWhiteSpace(target))
                {
                    Uri abs = Uri.TryCreate(target, UriKind.Absolute, out var u)
                        ? u
                        : (Uri.TryCreate(new Uri(pageUrl), target, out var rel) ? rel : null);
                    if (abs != null)
                    {
                        string md = await Http.GetStringAsync(abs);
                        if (!string.IsNullOrWhiteSpace(md)) return md;
                    }
                }
            }
            catch { }
            return null;
        }

        public static string GetFindAlternateMarkdownScript()
        {
            return @"(function(){ var l = document.querySelector('link[rel=""alternate""][type*=""markdown"" i]'); return l ? l.getAttribute('href') : ''; })();";
        }

        public static string GetPresentMarkdownScript(string markdownText, bool isDark, bool followTheme)
        {
            string html = ConvertMarkdownToSafeHtml(markdownText);
            string look = !followTheme ? "light" : (isDark ? "dark" : "light");
            return @"
(function(){
  'use strict';
  var styles = document.querySelectorAll('style,link[rel~=""stylesheet"" i]');
  for (var s = 0; s < styles.length; s++) {
    if ((styles[s].id || '').indexOf('sift-') !== 0) styles[s].remove();
  }
  document.documentElement.setAttribute('data-sift-look', " + ShieldBlocker.ToJsString(look) + @");
  var styleEl = document.createElement('style');
  styleEl.id = 'sift-reader-css';
  styleEl.textContent = " + ShieldBlocker.ToJsString(ReaderCss) + @";
  (document.head || document.documentElement).appendChild(styleEl);
  var wrap = document.createElement('div');
  wrap.id = 'sift-reader';
  var from = document.createElement('p');
  from.className = 'sift-from';
  from.textContent = (location.hostname || '').replace(/^www\./, '') + ' · markdown';
  wrap.appendChild(from);
  var content = document.createElement('div');
  content.innerHTML = " + ShieldBlocker.ToJsString(html) + @";
  wrap.appendChild(content);
  document.body.innerHTML = '';
  document.body.appendChild(wrap);
  window.scrollTo(0, 0);
  return 'on';
})();";
        }

        public static string ConvertMarkdownToSafeHtml(string md)
        {
            var sb = new StringBuilder();
            bool inCode = false;
            bool inList = false;
            foreach (string rawLine in (md ?? "").Replace("\r\n", "\n").Split('\n'))
            {
                string line = rawLine;
                if (line.TrimStart().StartsWith("```"))
                {
                    if (!inCode) { sb.Append("<pre><code>"); inCode = true; }
                    else { sb.Append("</code></pre>"); inCode = false; }
                    continue;
                }
                if (inCode)
                {
                    sb.Append(System.Net.WebUtility.HtmlEncode(line)).Append('\n');
                    continue;
                }
                string trimmed = line.Trim();
                if (string.IsNullOrEmpty(trimmed))
                {
                    if (inList) { sb.Append("</ul>"); inList = false; }
                    continue;
                }
                if (trimmed.StartsWith("- ") || trimmed.StartsWith("* "))
                {
                    if (!inList) { sb.Append("<ul>"); inList = true; }
                    sb.Append("<li>").Append(InlineMd(trimmed.Substring(2))).Append("</li>");
                    continue;
                }
                if (inList) { sb.Append("</ul>"); inList = false; }

                if (trimmed.StartsWith("### ")) sb.Append("<h3>").Append(InlineMd(trimmed.Substring(4))).Append("</h3>");
                else if (trimmed.StartsWith("## ")) sb.Append("<h2>").Append(InlineMd(trimmed.Substring(3))).Append("</h2>");
                else if (trimmed.StartsWith("# ")) sb.Append("<h1>").Append(InlineMd(trimmed.Substring(2))).Append("</h1>");
                else if (trimmed.StartsWith("> ")) sb.Append("<blockquote><p>").Append(InlineMd(trimmed.Substring(2))).Append("</p></blockquote>");
                else if (trimmed == "---" || trimmed == "***") sb.Append("<hr/>");
                else sb.Append("<p>").Append(InlineMd(trimmed)).Append("</p>");
            }
            if (inList) sb.Append("</ul>");
            if (inCode) sb.Append("</code></pre>");
            return sb.ToString();
        }

        private static string InlineMd(string s)
        {
            string enc = System.Net.WebUtility.HtmlEncode(s);
            enc = Regex.Replace(enc, @"`([^`]+)`", "<code>$1</code>");
            enc = Regex.Replace(enc, @"\*\*([^*]+)\*\*", "<strong>$1</strong>");
            enc = Regex.Replace(enc, @"\*([^*]+)\*", "<em>$1</em>");
            enc = Regex.Replace(enc, @"\[([^\]]+)\]\((https?://[^)]+)\)", "<a href=\"$2\">$1</a>");
            return enc;
        }

        private static readonly string ReaderCss = string.Join("", new[]
        {
            ":root{color-scheme:light;--r-ground:#fff;--r-ink:#171717;--r-quiet:#8c8c8c;--r-aside:#555;--r-rule:#e8e8e8;--r-code:#f5f5f5;--r-picture:none}",
            ":root[data-sift-look=dark]{color-scheme:dark;--r-ground:#1c1c1c;--r-ink:#e0e0e0;--r-quiet:#8a8a8a;--r-aside:#a8a8a8;--r-rule:#333;--r-code:#2a2a2a;--r-picture:brightness(.92)}",
            "html,body{background:var(--r-ground)!important;margin:0!important;padding:0!important}",
            "#sift-reader{max-width:38em;margin:0 auto;padding:64px 24px 140px;font:400 18px/1.72 Georgia,'Times New Roman',serif;color:var(--r-ink)}",
            "#sift-reader h1{font:600 30px/1.24 'Segoe UI',system-ui,sans-serif;margin:0 0 8px;letter-spacing:-0.01em}",
            "#sift-reader .sift-from{font:500 12px/1 'Segoe UI',system-ui,sans-serif;color:var(--r-quiet);margin:0 0 36px;text-transform:uppercase;letter-spacing:.06em}",
            "#sift-reader p{margin:0 0 1.35em}",
            "#sift-reader img,#sift-reader video{max-width:100%;height:auto;border-radius:6px;margin:1.6em 0;display:block;filter:var(--r-picture)}",
            "#sift-reader a{color:var(--r-ink);text-underline-offset:3px}",
            "#sift-reader h2,#sift-reader h3{font:600 20px/1.3 'Segoe UI',system-ui,sans-serif;margin:2em 0 .6em}",
            "#sift-reader pre,#sift-reader code{font-family:Consolas,'Cascadia Mono',monospace;font-size:14px}",
            "#sift-reader pre{background:var(--r-code);padding:14px;border-radius:8px;overflow:auto}",
            "#sift-reader :not(pre)>code{background:var(--r-code);padding:.1em .35em;border-radius:4px}",
            "#sift-reader blockquote{margin:1.6em 0;padding-left:1.2em;border-left:2px solid var(--r-rule);color:var(--r-aside)}",
            "#sift-reader ul,#sift-reader ol{margin:0 0 1.35em;padding-left:1.4em}",
            "#sift-reader ul{list-style:disc outside}#sift-reader ol{list-style:decimal outside}",
            "#sift-reader table{border-collapse:collapse;font:400 15px/1.5 'Segoe UI',system-ui,sans-serif;width:100%;margin:1.5em 0}",
            "#sift-reader th,#sift-reader td{border-bottom:1px solid var(--r-rule);padding:8px 12px 8px 0;text-align:left}",
            "#sift-reader hr{border:0;border-top:1px solid var(--r-rule);margin:2.4em 0}"
        });

        public static string GetToggleScript(bool isDark, bool followTheme)
        {
            string look = !followTheme ? "light" : (isDark ? "dark" : "light");
            return @"
(function(){
  'use strict';
  if (document.getElementById('sift-reader')) {
    location.reload();
    return 'off';
  }
  function proseScore(el) {
    var ps = el.querySelectorAll('p');
    if (ps.length < 2) return 0;
    var letters = 0;
    for (var i = 0; i < ps.length; i++) letters += (ps[i].innerText || '').length;
    if (letters < 300) return 0;
    var whole = (el.textContent || '').length;
    if (!whole) return 0;
    var inside = 0, links = el.querySelectorAll('a');
    for (var j = 0; j < links.length; j++) inside += (links[j].textContent || '').length;
    return letters * (1 - Math.min(inside / whole, 1));
  }
  function findBest() {
    var candidates = document.querySelectorAll('article,main,[role=main],.post,.entry,.article,.content,#content,section,div');
    var top = null, mark = 0;
    for (var i = 0; i < candidates.length; i++) {
      var el = candidates[i], s = proseScore(el);
      if (!s) continue;
      if (!top) { top = el; mark = s; continue; }
      if (top.contains(el)) { if (s * 1.25 > mark) { top = el; mark = s; } }
      else if (el.contains(top)) { if (s > mark * 1.25) { top = el; mark = s; } }
      else if (s > mark) { top = el; mark = s; }
    }
    return top;
  }
  var article = findBest();
  if (!article) return 'none';

  var clone = article.cloneNode(true);
  var trash = clone.querySelectorAll('script,style,noscript,nav,aside,form,button,.ads,.advertisement,[role=banner],[role=navigation]');
  for (var k = 0; k < trash.length; k++) trash[k].remove();

  var titleText = (document.querySelector('h1') && document.querySelector('h1').innerText.trim()) || document.title || location.hostname;
  var styles = document.querySelectorAll('style,link[rel~=""stylesheet"" i]');
  for (var s = 0; s < styles.length; s++) {
    if ((styles[s].id || '').indexOf('sift-') !== 0) styles[s].remove();
  }
  document.documentElement.setAttribute('data-sift-look', " + ShieldBlocker.ToJsString(look) + @");
  document.documentElement.removeAttribute('style');
  document.body.removeAttribute('style');

  var styleEl = document.createElement('style');
  styleEl.id = 'sift-reader-css';
  styleEl.textContent = " + ShieldBlocker.ToJsString(ReaderCss) + @";
  (document.head || document.documentElement).appendChild(styleEl);

  var wrap = document.createElement('div');
  wrap.id = 'sift-reader';
  var h1 = document.createElement('h1');
  h1.textContent = titleText;
  var from = document.createElement('p');
  from.className = 'sift-from';
  from.textContent = (location.hostname || '').replace(/^www\./, '');
  wrap.appendChild(h1);
  wrap.appendChild(from);
  wrap.appendChild(clone);
  document.body.innerHTML = '';
  document.body.appendChild(wrap);
  window.scrollTo(0, 0);
  return 'on';
})();";
        }
    }
}
