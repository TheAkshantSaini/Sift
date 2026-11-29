using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;

namespace Sift.Core
{
    public enum SiteSecurityKind
    {
        Secure = 0,
        NotSecure = 1,
        File = 2,
        Other = 3,
        Blank = 4
    }

    public sealed class AtRestAddress
    {
        public SiteSecurityKind Kind { get; set; }
        public string Lead { get; set; } = "";
        public string Name { get; set; } = "";
        public string Tail { get; set; } = "";

        public string FullText =>
            (Kind == SiteSecurityKind.NotSecure ? "Not secure - " : "") + Lead + Name + Tail;
    }

    /// <summary>
    /// Classifies typed input into URLs, local files, LAN/loopback addresses,
    /// or searches, and extracts safe registrable domains for display at rest.
    /// </summary>
    public static class AddressParser
    {
        private static readonly HashSet<string> InternalSchemes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "http", "https", "file", "about", "data", "sift", "chrome-extension"
        };

        private static readonly HashSet<string> MultiPartTlds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "co.uk", "org.uk", "ac.uk", "gov.uk", "co.jp", "ne.jp", "or.jp", "com.au",
            "net.au", "org.au", "co.nz", "co.in", "org.in", "com.br", "com.mx", "com.cn",
            "co.kr", "com.tw", "com.sg", "com.hk", "co.za", "com.tr", "com.ar", "com.ua"
        };

        private static readonly string[] LanSuffixes =
        {
            "local", "lan", "home", "home.arpa", "localdomain", "internal"
        };

        public static string StripWww(string host)
        {
            if (string.IsNullOrEmpty(host)) return "";
            if (host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) && host.Split('.').Length > 2)
                return host.Substring(4);
            return host;
        }

        public static string GetRegistrableDomain(string host)
        {
            if (string.IsNullOrWhiteSpace(host)) return "";
            string clean = host.Trim().TrimEnd('.').ToLowerInvariant();
            if (IsIpAddress(clean)) return clean;

            string[] parts = clean.Split('.');
            if (parts.Length <= 2) return clean;

            string lastTwo = parts[parts.Length - 2] + "." + parts[parts.Length - 1];
            if (MultiPartTlds.Contains(lastTwo) && parts.Length >= 3)
            {
                return parts[parts.Length - 3] + "." + lastTwo;
            }
            return lastTwo;
        }

        public static bool IsIpAddress(string host)
        {
            if (string.IsNullOrWhiteSpace(host)) return false;
            string stripped = host.Trim('[', ']');
            IPAddress addr;
            return IPAddress.TryParse(stripped, out addr);
        }

        public static bool IsLoopback(string host)
        {
            if (string.IsNullOrWhiteSpace(host)) return false;
            string lower = host.Trim('[', ']').ToLowerInvariant();
            if (lower == "localhost" || lower.EndsWith(".localhost") || lower == "::1" || lower == "0.0.0.0")
                return true;
            IPAddress ip;
            if (IPAddress.TryParse(lower, out ip))
            {
                return IPAddress.IsLoopback(ip);
            }
            return false;
        }

        public static bool IsLanOrPrivateHost(string host)
        {
            if (string.IsNullOrWhiteSpace(host)) return false;
            string lower = host.Trim('[', ']').ToLowerInvariant();
            if (IsLoopback(lower)) return true;
            foreach (string sfx in LanSuffixes)
            {
                if (lower == sfx || lower.EndsWith("." + sfx)) return true;
            }
            IPAddress ip;
            if (IPAddress.TryParse(lower, out ip) && ip.AddressFamily == AddressFamily.InterNetwork)
            {
                byte[] b = ip.GetAddressBytes();
                if (b[0] == 10) return true;
                if (b[0] == 192 && b[1] == 168) return true;
                if (b[0] == 172 && b[1] >= 16 && b[1] <= 31) return true;
            }
            return false;
        }

        /// <summary>
        /// Parses an explicit URL or host-like string into a navigable URI.
        /// Returns null when the input looks like search words instead of an address.
        /// </summary>
        public static Uri TryParseAddress(string rawInput)
        {
            if (string.IsNullOrWhiteSpace(rawInput)) return null;
            string text = rawInput.Trim();

            // Local Windows file path (C:\..., \\server\...)
            if ((text.Length >= 3 && char.IsLetter(text[0]) && text[1] == ':' && (text[2] == '\\' || text[2] == '/'))
                || text.StartsWith(@"\\"))
            {
                if (File.Exists(text))
                {
                    return new Uri(Path.GetFullPath(text));
                }
            }

            if (text.Contains(" ")) return null;

            int schemeSplit = text.IndexOf("://", StringComparison.Ordinal);
            if (schemeSplit > 0)
            {
                string scheme = text.Substring(0, schemeSplit).ToLowerInvariant();
                if (!InternalSchemes.Contains(scheme)) return null;
                Uri parsed;
                if (Uri.TryCreate(text, UriKind.Absolute, out parsed))
                {
                    return NormalizeReachable(parsed);
                }
                return null;
            }

            if (text.StartsWith("about:", StringComparison.OrdinalIgnoreCase) ||
                text.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            {
                Uri parsed;
                return Uri.TryCreate(text, UriKind.Absolute, out parsed) ? parsed : null;
            }

            // Head before path/query/hash
            int stop = text.IndexOfAny(new[] { '/', '?', '#' });
            string head = stop >= 0 ? text.Substring(0, stop) : text;
            if (head.Contains("@")) return null; // Email address

            if (head.StartsWith("[::1]", StringComparison.OrdinalIgnoreCase))
            {
                Uri ipv6;
                return Uri.TryCreate("http://" + text, UriKind.Absolute, out ipv6) ? ipv6 : null;
            }

            int colonIdx = head.LastIndexOf(':');
            string host = colonIdx > 0 ? head.Substring(0, colonIdx) : head;
            if (colonIdx > 0)
            {
                int port;
                if (!int.TryParse(head.Substring(colonIdx + 1), out port) || port < 1 || port > 65535)
                    return null;
            }

            if (!LooksLikeHost(host)) return null;
            string defaultScheme = IsLanOrPrivateHost(host) ? "http://" : "https://";
            Uri finalUri;
            if (Uri.TryCreate(defaultScheme + text, UriKind.Absolute, out finalUri))
            {
                return NormalizeReachable(finalUri);
            }
            return null;
        }

        public static Uri NormalizeReachable(Uri uri)
        {
            if (uri == null) return null;
            if (string.Equals(uri.Host, "0.0.0.0", StringComparison.OrdinalIgnoreCase)
                && (uri.Scheme == "http" || uri.Scheme == "https"))
            {
                var builder = new UriBuilder(uri) { Host = "localhost" };
                return builder.Uri;
            }
            return uri;
        }

        public static bool LooksLikeHost(string host)
        {
            if (string.IsNullOrWhiteSpace(host)) return false;
            string lower = host.ToLowerInvariant();
            if (lower == "localhost") return true;

            IPAddress ip;
            if (IPAddress.TryParse(lower, out ip) && ip.AddressFamily == AddressFamily.InterNetwork)
            {
                // Require 4 dotted octets so "10.io" isn't confused and "127.0" isn't accepted as IP
                return lower.Split('.').Length == 4;
            }

            string[] labels = lower.Split('.');
            if (labels.Length < 2) return false;

            foreach (string label in labels)
            {
                if (string.IsNullOrEmpty(label) || label.StartsWith("-") || label.EndsWith("-"))
                    return false;
                foreach (char ch in label)
                {
                    if (!(char.IsLetterOrDigit(ch) || ch == '-')) return false;
                }
            }

            string tld = labels[labels.Length - 1];
            return tld.Length >= 2 && tld.All(char.IsLetter);
        }

        /// <summary>
        /// Editable representation of the URL (strips https:// and trailing / only
        /// when re-parsing returns the exact same URL).
        /// </summary>
        public static string Editable(string rawUrl)
        {
            if (string.IsNullOrWhiteSpace(rawUrl)) return "";
            Uri uri;
            if (!Uri.TryCreate(rawUrl, UriKind.Absolute, out uri)) return rawUrl;
            string full = uri.AbsoluteUri;
            string prefix = uri.Scheme + "://";
            if (!full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return full;

            string withoutScheme = full.Substring(prefix.Length);
            var candidates = new List<string>();
            if (uri.AbsolutePath == "/" && string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment) && withoutScheme.EndsWith("/"))
            {
                candidates.Add(withoutScheme.Substring(0, withoutScheme.Length - 1));
            }
            candidates.Add(withoutScheme);

            foreach (string cand in candidates)
            {
                Uri roundTrip = TryParseAddress(cand);
                if (roundTrip != null &&
                    (string.Equals(roundTrip.AbsoluteUri, full, StringComparison.Ordinal) ||
                     string.Equals(roundTrip.AbsoluteUri + "/", full, StringComparison.Ordinal)))
                {
                    return cand;
                }
            }
            return full;
        }

        public static string Pretty(string rawUrl)
        {
            Uri uri;
            if (!Uri.TryCreate(rawUrl ?? "", UriKind.Absolute, out uri)) return rawUrl ?? "";
            if (uri.Scheme != "http" && uri.Scheme != "https") return rawUrl;
            string host = StripWww(uri.Host);
            string path = uri.AbsolutePath;
            return (string.IsNullOrEmpty(path) || path == "/") ? host : host + path;
        }

        public static AtRestAddress GetAtRest(string rawUrl)
        {
            if (string.IsNullOrWhiteSpace(rawUrl) || rawUrl == "about:blank")
            {
                return new AtRestAddress { Kind = SiteSecurityKind.Blank };
            }

            Uri uri;
            if (!Uri.TryCreate(rawUrl, UriKind.Absolute, out uri))
            {
                return new AtRestAddress { Kind = SiteSecurityKind.Other, Name = rawUrl };
            }

            string scheme = uri.Scheme.ToLowerInvariant();
            if (scheme == "http" || scheme == "https")
            {
                string ascii = uri.IdnHost.ToLowerInvariant().TrimEnd('.');
                bool isIp = IsIpAddress(ascii);
                string bare = isIp ? ascii : StripWww(ascii);
                string reg = isIp ? bare : GetRegistrableDomain(bare);
                string display = DecodeIdnSafely(bare);

                string lead = "";
                string name = display;
                if (!isIp)
                {
                    int regLabels = reg.Split('.').Length;
                    string[] labels = display.Split('.');
                    if (labels.Length > regLabels)
                    {
                        name = string.Join(".", labels.Skip(labels.Length - regLabels));
                        lead = string.Join(".", labels.Take(labels.Length - regLabels)) + ".";
                    }
                }
                else if (ascii.Contains(":"))
                {
                    name = "[" + ascii + "]";
                }

                string tail = uri.IsDefaultPort ? "" : ":" + uri.Port;
                bool local = IsLoopback(ascii);
                return new AtRestAddress
                {
                    Kind = (scheme == "https" || local) ? SiteSecurityKind.Secure : SiteSecurityKind.NotSecure,
                    Lead = lead,
                    Name = name,
                    Tail = tail
                };
            }

            if (scheme == "file")
            {
                string fileName = Path.GetFileName(uri.LocalPath);
                return new AtRestAddress
                {
                    Kind = SiteSecurityKind.File,
                    Name = string.IsNullOrEmpty(fileName) ? "File" : fileName
                };
            }

            if (scheme == "chrome-extension")
            {
                return new AtRestAddress { Kind = SiteSecurityKind.Other, Name = "Extension page" };
            }

            return new AtRestAddress { Kind = SiteSecurityKind.Other, Name = scheme + " page" };
        }

        private static string DecodeIdnSafely(string asciiHost)
        {
            if (!asciiHost.Contains("xn--")) return asciiHost;
            try
            {
                var idn = new IdnMapping();
                string unicode = idn.GetUnicode(asciiHost);
                // Guard mixed-script spoofing: only show Unicode if all non-ASCII chars belong to a single non-confusable script
                bool hasLatin = false, hasCyrillic = false, hasGreek = false;
                foreach (char c in unicode)
                {
                    if (c >= 'A' && c <= 'Z' || c >= 'a' && c <= 'z') hasLatin = true;
                    else if (c >= '\u0400' && c <= '\u04FF') hasCyrillic = true;
                    else if (c >= '\u0370' && c <= '\u03FF') hasGreek = true;
                }
                if ((hasLatin && hasCyrillic) || (hasLatin && hasGreek) || (hasCyrillic && hasGreek))
                {
                    return asciiHost;
                }
                return unicode;
            }
            catch
            {
                return asciiHost;
            }
        }
    }
}
