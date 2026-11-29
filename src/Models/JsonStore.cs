using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using Sift.Core;

namespace Sift.Models
{
    /// <summary>
    /// Atomic local-first persistence under %LocalAppData%\Sift (or SIFT_DATA_DIR).
    /// Matches Search's philosophy: small readable JSON files, quarantine-on-corrupt,
    /// zero cloud lock-in or telemetry.
    /// </summary>
    public static class JsonStore
    {
        private static readonly object WriteLock = new object();
        private static string _overrideDir;

        public static string DataDirectory
        {
            get
            {
                if (!string.IsNullOrEmpty(_overrideDir)) return _overrideDir;
                var env = Environment.GetEnvironmentVariable("SIFT_DATA_DIR");
                if (!string.IsNullOrWhiteSpace(env)) return env;
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Sift");
            }
        }

        public static void SetTestDataDirectory(string dir)
        {
            _overrideDir = dir;
        }

        public static string FilePath(string name)
        {
            return Path.Combine(DataDirectory, name);
        }

        public static JavaScriptSerializer CreateSerializer()
        {
            return new JavaScriptSerializer
            {
                MaxJsonLength = int.MaxValue,
                RecursionLimit = 64
            };
        }

        public static T Read<T>(string fileName, Func<T> fallback) where T : class
        {
            string path = FilePath(fileName);
            if (!File.Exists(path)) return fallback();
            try
            {
                string json = File.ReadAllText(path, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(json)) return fallback();
                var result = CreateSerializer().Deserialize<T>(json);
                return result ?? fallback();
            }
            catch
            {
                Quarantine(path);
                return fallback();
            }
        }

        public static void Write<T>(string fileName, T value)
        {
            string path = FilePath(fileName);
            string json = CreateSerializer().Serialize(value);
            WriteRawText(path, json);
        }

        public static void WriteRawText(string path, string content)
        {
            lock (WriteLock)
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                string tmp = path + ".tmp." + Guid.NewGuid().ToString("N");
                File.WriteAllText(tmp, content, new UTF8Encoding(false));
                if (File.Exists(path))
                {
                    File.Replace(tmp, path, null);
                }
                else
                {
                    File.Move(tmp, path);
                }
            }
        }

        private static void Quarantine(string path)
        {
            try
            {
                if (!File.Exists(path)) return;
                string stamp = DateTime.UtcNow.ToString("yyyyMMddHHmmss");
                string dest = path + ".corrupt-" + stamp;
                File.Move(path, dest);
            }
            catch
            {
                // Best-effort quarantine
            }
        }
    }

    /// <summary>
    /// Windows DPAPI encrypted local credential vault.
    /// Secrets are encrypted per current Windows user with ProtectedData and
    /// never stored in plaintext on disk or exposed to list-only queries.
    /// </summary>
    public static class VaultStore
    {
        private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("Sift.Vault.DPAPI.v1");
        private static readonly object Sync = new object();
        private static List<StoredLogin> _cache;

        private static string VaultPath => JsonStore.FilePath("vault.dat");

        private static List<StoredLogin> LoadAllInternal()
        {
            lock (Sync)
            {
                if (_cache != null) return _cache;
                string path = VaultPath;
                if (!File.Exists(path))
                {
                    _cache = new List<StoredLogin>();
                    return _cache;
                }
                try
                {
                    byte[] encrypted = File.ReadAllBytes(path);
                    byte[] plain = ProtectedData.Unprotect(encrypted, Entropy, DataProtectionScope.CurrentUser);
                    string json = Encoding.UTF8.GetString(plain);
                    var list = JsonStore.CreateSerializer().Deserialize<List<StoredLogin>>(json);
                    _cache = list ?? new List<StoredLogin>();
                }
                catch
                {
                    _cache = new List<StoredLogin>();
                }
                return _cache;
            }
        }

        private static void SaveAllInternal(List<StoredLogin> items)
        {
            lock (Sync)
            {
                _cache = items;
                string dir = Path.GetDirectoryName(VaultPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                string json = JsonStore.CreateSerializer().Serialize(items);
                byte[] plain = Encoding.UTF8.GetBytes(json);
                byte[] encrypted = ProtectedData.Protect(plain, Entropy, DataProtectionScope.CurrentUser);
                string tmp = VaultPath + ".tmp." + Guid.NewGuid().ToString("N");
                File.WriteAllBytes(tmp, encrypted);
                if (File.Exists(VaultPath))
                {
                    File.Replace(tmp, VaultPath, null);
                }
                else
                {
                    File.Move(tmp, VaultPath);
                }
            }
        }

        public static void ResetCache()
        {
            lock (Sync) { _cache = null; }
        }

        public static List<KeptCredential> ListAll()
        {
            lock (Sync)
            {
                return LoadAllInternal()
                    .Select(ToKept)
                    .OrderBy(k => k.Host, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(k => k.Username, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
        }

        public static List<KeptCredential> KeptForHost(string host, bool wide = true, bool allowHttpOnly = false)
        {
            if (string.IsNullOrWhiteSpace(host)) return new List<KeptCredential>();
            string normHost = AddressParser.StripWww(host.ToLowerInvariant());
            string regDomain = AddressParser.GetRegistrableDomain(normHost);

            lock (Sync)
            {
                var all = LoadAllInternal().Where(item => allowHttpOnly || !item.IsHttpOnly).ToList();
                var exact = all
                    .Where(i => string.Equals(AddressParser.StripWww(i.Host), normHost, StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(i => i.LastUsedUtcTicks)
                    .Select(ToKept);

                if (!wide) return exact.ToList();

                var wider = all
                    .Where(i => !string.Equals(AddressParser.StripWww(i.Host), normHost, StringComparison.OrdinalIgnoreCase)
                                && string.Equals(AddressParser.GetRegistrableDomain(i.Host), regDomain, StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(i => i.LastUsedUtcTicks)
                    .Select(ToKept);

                return exact.Concat(wider).ToList();
            }
        }

        public static string GetSecret(string host, string username)
        {
            if (string.IsNullOrEmpty(host)) return null;
            lock (Sync)
            {
                var found = LoadAllInternal().FirstOrDefault(i =>
                    string.Equals(i.Host, host, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(i.Username, username ?? "", StringComparison.Ordinal));
                return found?.Password;
            }
        }

        public static bool Save(string host, string username, string password, bool isHttpOnly = false)
        {
            if (string.IsNullOrWhiteSpace(host) || string.IsNullOrEmpty(password)) return false;
            string cleanHost = host.Trim().ToLowerInvariant();
            string cleanUser = username ?? "";
            lock (Sync)
            {
                var items = LoadAllInternal().ToList();
                var existing = items.FirstOrDefault(i =>
                    string.Equals(i.Host, cleanHost, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(i.Username, cleanUser, StringComparison.Ordinal));
                if (existing != null)
                {
                    existing.Password = password;
                    existing.LastUsedUtcTicks = DateTime.UtcNow.Ticks;
                    existing.IsHttpOnly = isHttpOnly;
                }
                else
                {
                    items.Add(new StoredLogin
                    {
                        Host = cleanHost,
                        Username = cleanUser,
                        Password = password,
                        LastUsedUtcTicks = DateTime.UtcNow.Ticks,
                        IsHttpOnly = isHttpOnly
                    });
                }
                SaveAllInternal(items);
                return true;
            }
        }

        public static void MarkUsed(string host, string username)
        {
            lock (Sync)
            {
                var items = LoadAllInternal().ToList();
                var existing = items.FirstOrDefault(i =>
                    string.Equals(i.Host, host, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(i.Username, username ?? "", StringComparison.Ordinal));
                if (existing != null)
                {
                    existing.LastUsedUtcTicks = DateTime.UtcNow.Ticks;
                    SaveAllInternal(items);
                }
            }
        }

        public static bool Remove(string host, string username)
        {
            lock (Sync)
            {
                var items = LoadAllInternal().ToList();
                int removed = items.RemoveAll(i =>
                    string.Equals(i.Host, host, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(i.Username, username ?? "", StringComparison.Ordinal));
                if (removed > 0)
                {
                    SaveAllInternal(items);
                    return true;
                }
                return false;
            }
        }

        /// <summary>
        /// Imports Chrome/Edge/Brave/Arc exported password CSV (name,url,username,password).
        /// </summary>
        public static int ImportCsv(string csvPath)
        {
            if (!File.Exists(csvPath)) return 0;
            string[] lines = File.ReadAllLines(csvPath, Encoding.UTF8);
            if (lines.Length < 2) return 0;

            var headers = ParseCsvRow(lines[0]).Select(h => h.Trim().ToLowerInvariant()).ToList();
            int urlIdx = headers.IndexOf("url");
            if (urlIdx < 0) urlIdx = headers.IndexOf("origin");
            int userIdx = headers.IndexOf("username");
            int passIdx = headers.IndexOf("password");
            if (urlIdx < 0 || userIdx < 0 || passIdx < 0) return 0;

            int imported = 0;
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var cols = ParseCsvRow(lines[i]);
                if (cols.Count <= Math.Max(urlIdx, Math.Max(userIdx, passIdx))) continue;
                string rawUrl = cols[urlIdx].Trim();
                string user = cols[userIdx].Trim();
                string pass = cols[passIdx];
                if (string.IsNullOrEmpty(rawUrl) || string.IsNullOrEmpty(pass)) continue;

                Uri uri;
                string host = Uri.TryCreate(rawUrl, UriKind.Absolute, out uri) ? uri.Host : rawUrl;
                bool isHttp = uri != null && string.Equals(uri.Scheme, "http", StringComparison.OrdinalIgnoreCase);
                if (!string.IsNullOrWhiteSpace(host) && Save(host, user, pass, isHttp))
                {
                    imported++;
                }
            }
            return imported;
        }

        private static List<string> ParseCsvRow(string line)
        {
            var cols = new List<string>();
            var sb = new StringBuilder();
            bool inQuotes = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (inQuotes)
                {
                    if (c == '"')
                    {
                        if (i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                        else inQuotes = false;
                    }
                    else sb.Append(c);
                }
                else
                {
                    if (c == '"') inQuotes = true;
                    else if (c == ',') { cols.Add(sb.ToString()); sb.Clear(); }
                    else sb.Append(c);
                }
            }
            cols.Add(sb.ToString());
            return cols;
        }

        private static KeptCredential ToKept(StoredLogin item)
        {
            return new KeptCredential
            {
                Host = item.Host,
                Username = item.Username,
                LastUsedUtcTicks = item.LastUsedUtcTicks,
                IsHttpOnly = item.IsHttpOnly
            };
        }
    }
}
