using System;
using System.Collections.Generic;
using System.Linq;

namespace Sift.Core
{
    /// <summary>
    /// Strips tracking query parameters before copying or sharing links.
    /// </summary>
    public static class CleanLinks
    {
        private static readonly HashSet<string> ExactTrackingParams = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "fbclid", "gclid", "dclid", "gbraid", "wbraid", "msclkid", "twclid", "yclid",
            "mc_cid", "mc_eid", "igshid", "igsh", "si", "_hsenc", "_hsmi", "hsCtaTracking",
            "mkt_tok", "vero_id", "oly_anon_id", "oly_enc_id", "rb_clickid", "wickedid",
            "ref_src", "ref_url", "spm", "scm", "icid", "ncid", "sr_share"
        };

        public static string StripTracking(string rawUrl)
        {
            if (string.IsNullOrWhiteSpace(rawUrl)) return rawUrl ?? "";
            Uri uri;
            if (!Uri.TryCreate(rawUrl, UriKind.Absolute, out uri)) return rawUrl;
            if (string.IsNullOrEmpty(uri.Query) || uri.Query == "?") return rawUrl;

            string query = uri.Query.TrimStart('?');
            string[] parts = query.Split(new[] { '&' }, StringSplitOptions.RemoveEmptyEntries);
            var kept = new List<string>();
            foreach (string part in parts)
            {
                int eq = part.IndexOf('=');
                string key = Uri.UnescapeDataString(eq >= 0 ? part.Substring(0, eq) : part);
                if (IsTrackingParam(key)) continue;
                kept.Add(part);
            }

            if (kept.Count == parts.Length) return rawUrl;

            var builder = new UriBuilder(uri)
            {
                Query = kept.Count > 0 ? string.Join("&", kept) : ""
            };
            // UriBuilder preserves default ports unless cleared or handled cleanly
            string result = builder.Uri.AbsoluteUri;
            return result;
        }

        public static string FormatMarkdownLink(string title, string rawUrl)
        {
            string cleanUrl = StripTracking(rawUrl);
            string safeTitle = (title ?? cleanUrl)
                .Replace("[", "\\[")
                .Replace("]", "\\]")
                .Trim();
            return $"[{safeTitle}]({cleanUrl})";
        }

        private static bool IsTrackingParam(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            if (key.StartsWith("utm_", StringComparison.OrdinalIgnoreCase)) return true;
            if (key.StartsWith("ga_", StringComparison.OrdinalIgnoreCase)) return true;
            return ExactTrackingParams.Contains(key);
        }
    }
}
