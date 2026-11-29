using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;
using Sift.Models;

namespace Sift.Core
{
    /// <summary>
    /// On-demand page translation (never translates without user action or explicit
    /// per-site opt-in) and Markdown twin support for Reading Mode.
    /// </summary>
    public static class TranslateService
    {
        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };

        public static readonly (string Code, string Name)[] SupportedLanguages =
        {
            ("en", "English"),
            ("es", "Spanish"),
            ("fr", "French"),
            ("de", "German"),
            ("ja", "Japanese"),
            ("zh", "Chinese"),
            ("hi", "Hindi"),
            ("pt", "Portuguese"),
            ("it", "Italian"),
            ("ko", "Korean")
        };

        /// <summary>
        /// Translates chunks using Google's public gtx endpoint when the user explicitly
        /// clicks Translate Page (or enables Always Translate for a site).
        /// </summary>
        public static async Task<List<string>> TranslateBatchAsync(List<string> texts, string targetLang)
        {
            var results = new List<string>(texts.Count);
            if (texts.Count == 0) return results;

            string lang = string.IsNullOrWhiteSpace(targetLang) ? "en" : targetLang;
            const string sep = "\n[[SIFT_SEG]]\n";
            string joined = string.Join(sep, texts);
            try
            {
                string url = $"https://translate.googleapis.com/translate_a/single?client=gtx&sl=auto&tl={Uri.EscapeDataString(lang)}&dt=t&q={Uri.EscapeDataString(joined)}";
                string json = await Http.GetStringAsync(url);
                var outer = JsonStore.CreateSerializer().Deserialize<object[]>(json);
                if (outer != null && outer.Length > 0 && outer[0] is object[] segs)
                {
                    var sb = new System.Text.StringBuilder();
                    foreach (var seg in segs)
                    {
                        if (seg is object[] pair && pair.Length > 0 && pair[0] != null)
                        {
                            sb.Append(pair[0].ToString());
                        }
                    }
                    string[] split = sb.ToString().Split(new[] { "[[SIFT_SEG]]" }, StringSplitOptions.None);
                    for (int i = 0; i < texts.Count; i++)
                    {
                        results.Add(i < split.Length ? split[i].Trim() : texts[i]);
                    }
                    return results;
                }
            }
            catch { }

            return texts;
        }

        public static string ExtractPageChunksScript()
        {
            return @"
(function(){
  'use strict';
  if (window.__siftTranslatedOrig) {
    for (var i = 0; i < window.__siftTranslatedOrig.length; i++) {
      var item = window.__siftTranslatedOrig[i];
      if (item.node && item.node.parentNode) item.node.nodeValue = item.text;
    }
    window.__siftTranslatedOrig = null;
    return JSON.stringify({ restored: true });
  }
  var walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT, null, false);
  var nodes = [], texts = [], node;
  while ((node = walker.nextNode())) {
    var p = node.parentElement;
    if (!p || /^(SCRIPT|STYLE|NOSCRIPT|CODE|PRE|TEXTAREA|INPUT)$/.test(p.tagName)) continue;
    var val = (node.nodeValue || '').trim();
    if (val.length < 3 || val.length > 600) continue;
    nodes.push(node);
    texts.push(val);
    if (texts.length >= 60) break;
  }
  window.__siftTranslatedNodes = nodes;
  window.__siftTranslatedOrig = nodes.map(function(n, idx){ return { node: n, text: texts[idx] }; });
  return JSON.stringify({ restored: false, texts: texts });
})();";
        }

        public static string ApplyTranslationsScript(List<string> translated)
        {
            string arrJson = JsonStore.CreateSerializer().Serialize(translated);
            return @"
(function(){
  var list = " + arrJson + @";
  var nodes = window.__siftTranslatedNodes || [];
  for (var i = 0; i < nodes.length && i < list.length; i++) {
    if (nodes[i] && list[i]) nodes[i].nodeValue = list[i];
  }
})();";
        }
    }
}
