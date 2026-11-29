using System;
using System.IO;
using Sift.Models;

namespace Sift.Core
{
    /// <summary>
    /// Syncs spaces, bookmarks, hidden elements, site styles, and sessions
    /// through a user-chosen shared folder (OneDrive, Dropbox, Syncthing, or NAS).
    /// </summary>
    public static class FolderSyncService
    {
        private static readonly string[] SyncedFiles =
        {
            "spaces.json",
            "bookmarks.json",
            "hidden.json",
            "site-styles.json",
            "site-zoom.json",
            "session.json"
        };

        public static string SyncNow(string syncFolderPath)
        {
            if (string.IsNullOrWhiteSpace(syncFolderPath)) return "No sync folder chosen.";
            try
            {
                Directory.CreateDirectory(syncFolderPath);
                int pushed = 0, pulled = 0;

                foreach (string name in SyncedFiles)
                {
                    string localPath = JsonStore.FilePath(name);
                    string remotePath = Path.Combine(syncFolderPath, name);

                    bool hasLocal = File.Exists(localPath);
                    bool hasRemote = File.Exists(remotePath);

                    if (hasLocal && !hasRemote)
                    {
                        JsonStore.WriteRawText(remotePath, File.ReadAllText(localPath));
                        pushed++;
                    }
                    else if (!hasLocal && hasRemote)
                    {
                        JsonStore.WriteRawText(localPath, File.ReadAllText(remotePath));
                        pulled++;
                    }
                    else if (hasLocal && hasRemote)
                    {
                        DateTime localTs = File.GetLastWriteTimeUtc(localPath);
                        DateTime remoteTs = File.GetLastWriteTimeUtc(remotePath);
                        if (localTs > remoteTs.AddSeconds(2))
                        {
                            JsonStore.WriteRawText(remotePath, File.ReadAllText(localPath));
                            pushed++;
                        }
                        else if (remoteTs > localTs.AddSeconds(2))
                        {
                            JsonStore.WriteRawText(localPath, File.ReadAllText(remotePath));
                            pulled++;
                        }
                    }
                }
                return $"Synced ({pushed} uploaded, {pulled} pulled).";
            }
            catch (Exception ex)
            {
                return "Sync error: " + ex.Message;
            }
        }
    }
}
