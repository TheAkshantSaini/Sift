using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography.X509Certificates;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Sift.Core
{
    public sealed class UpdateCheckResult
    {
        public bool Success { get; set; }
        public bool UpdateAvailable { get; set; }
        public string CurrentVersion { get; set; } = UpdaterService.CurrentVersion;
        public string LatestVersion { get; set; } = "";
        public string DownloadUrl { get; set; } = "";
        public string Notes { get; set; } = "";
        public string StatusMessage { get; set; } = "";
    }

    /// <summary>
    /// Opt-in Windows update feed checker and binary Authenticode inspector.
    /// Never phones home automatically without explicit user action.
    /// </summary>
    public static class UpdaterService
    {
        public const string CurrentVersion = "1.1.0";
        public const string DefaultReleasesApiUrl = "https://api.github.com/repos/TheAkshantSaini/Sift/releases/latest";

        private static readonly HttpClient Http = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(5)
        };

        static UpdaterService()
        {
            Http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "SiftBrowser/" + CurrentVersion);
            Http.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/json");
        }

        public static string NormalizeVersion(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "0.0.0";
            string s = raw.Trim();
            if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase)) s = s.Substring(1);
            int dash = s.IndexOf('-');
            if (dash > 0) s = s.Substring(0, dash);
            return s.Trim();
        }

        /// <summary>
        /// Returns positive if latest > current, 0 if equal, negative if latest < current.
        /// </summary>
        public static int CompareVersions(string current, string latest)
        {
            Version cv, lv;
            string nc = NormalizeVersion(current);
            string nl = NormalizeVersion(latest);
            if (!Version.TryParse(nc, out cv)) cv = new Version(0, 0, 0);
            if (!Version.TryParse(nl, out lv)) lv = new Version(0, 0, 0);
            int cmp = lv.CompareTo(cv);
            return cmp;
        }

        public static UpdateCheckResult ParseReleaseJson(string json, string currentVersion = CurrentVersion)
        {
            var res = new UpdateCheckResult { CurrentVersion = currentVersion };
            if (string.IsNullOrWhiteSpace(json))
            {
                res.StatusMessage = "Empty response from update feed.";
                return res;
            }

            try
            {
                var ser = new JavaScriptSerializer();
                var map = ser.Deserialize<Dictionary<string, object>>(json);
                if (map == null)
                {
                    res.StatusMessage = "Invalid JSON in update feed.";
                    return res;
                }

                string tag = "";
                if (map.ContainsKey("tag_name") && map["tag_name"] != null) tag = map["tag_name"].ToString();
                else if (map.ContainsKey("version") && map["version"] != null) tag = map["version"].ToString();

                string url = "";
                if (map.ContainsKey("downloadUrl") && map["downloadUrl"] != null) url = map["downloadUrl"].ToString();
                else if (map.ContainsKey("html_url") && map["html_url"] != null) url = map["html_url"].ToString();

                string notes = map.ContainsKey("notes") && map["notes"] != null ? map["notes"].ToString()
                    : (map.ContainsKey("body") && map["body"] != null ? map["body"].ToString() : "");

                res.LatestVersion = NormalizeVersion(tag);
                res.DownloadUrl = url;
                res.Notes = notes;

                if (string.IsNullOrEmpty(res.LatestVersion) || res.LatestVersion == "0.0.0")
                {
                    res.StatusMessage = "Release manifest did not include a version field.";
                    return res;
                }

                res.Success = true;
                res.UpdateAvailable = CompareVersions(currentVersion, res.LatestVersion) > 0;
                res.StatusMessage = res.UpdateAvailable
                    ? $"Update available: v{res.LatestVersion} (installed v{currentVersion})"
                    : $"Up to date (v{currentVersion})";
                return res;
            }
            catch (Exception ex)
            {
                res.StatusMessage = "Failed to parse update feed: " + ex.Message;
                return res;
            }
        }

        public static async Task<UpdateCheckResult> CheckForUpdatesAsync(string feedUrl)
        {
            string target = string.IsNullOrWhiteSpace(feedUrl) ? DefaultReleasesApiUrl : feedUrl.Trim();

            Uri uri;
            if (!Uri.TryCreate(target, UriKind.Absolute, out uri) || uri.Scheme != Uri.UriSchemeHttps)
            {
                return new UpdateCheckResult
                {
                    StatusMessage = "Update feed URL must use https://."
                };
            }

            try
            {
                string json = await Http.GetStringAsync(uri).ConfigureAwait(false);
                return ParseReleaseJson(json, CurrentVersion);
            }
            catch (Exception ex)
            {
                return new UpdateCheckResult
                {
                    StatusMessage = "Update check failed: " + ex.Message
                };
            }
        }

        public static string GetBinarySignatureSummary()
        {
            try
            {
                string exe = Assembly.GetExecutingAssembly().Location;
                if (string.IsNullOrEmpty(exe)) return "Portable build";
                var cert = X509Certificate.CreateFromSignedFile(exe);
                return cert != null ? "Signed by " + cert.Subject : "Portable unsigned build";
            }
            catch
            {
                return "Local portable build (winget / self-built)";
            }
        }
    }
}
