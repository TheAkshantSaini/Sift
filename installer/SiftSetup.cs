using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Windows;
using Microsoft.Win32;

namespace SiftSetup
{
    public static class Program
    {
        private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\SiftBrowser";

        [STAThread]
        public static int Main(string[] args)
        {
            string installDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Programs",
                "Sift");

            if (args != null && args.Length > 0 &&
                string.Equals(args[0], "--uninstall", StringComparison.OrdinalIgnoreCase))
            {
                return Uninstall(installDir);
            }

            bool quiet = args != null && Array.Exists(args, a => string.Equals(a, "--quiet", StringComparison.OrdinalIgnoreCase));

            try
            {
                StopRunningSift();
                Directory.CreateDirectory(installDir);

                using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("SiftPayload.zip"))
                {
                    if (stream == null)
                    {
                        if (!quiet) MessageBox.Show("Embedded Sift payload is missing.", "Sift Installer", MessageBoxButton.OK, MessageBoxImage.Error);
                        return 1;
                    }

                    using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
                    {
                        foreach (var entry in archive.Entries)
                        {
                            if (string.IsNullOrEmpty(entry.Name)) continue;
                            string destPath = Path.GetFullPath(Path.Combine(installDir, entry.FullName));
                            if (!destPath.StartsWith(Path.GetFullPath(installDir), StringComparison.OrdinalIgnoreCase)) continue;
                            Directory.CreateDirectory(Path.GetDirectoryName(destPath));
                            entry.ExtractToFile(destPath, overwrite: true);
                        }
                    }
                }

                string exePath = Path.Combine(installDir, "Sift.exe");
                string setupDest = Path.Combine(installDir, "Sift-Uninstall.exe");
                try { File.Copy(Assembly.GetExecutingAssembly().Location, setupDest, overwrite: true); } catch { }

                CreateShortcut(
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Sift.lnk"),
                    exePath,
                    installDir,
                    "Sift — Lightweight Privacy Browser");
                CreateShortcut(
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Sift.lnk"),
                    exePath,
                    installDir,
                    "Sift — Lightweight Privacy Browser");

                RegisterUninstall(installDir, exePath, setupDest);

                if (!quiet && File.Exists(exePath))
                {
                    Process.Start(new ProcessStartInfo(exePath) { WorkingDirectory = installDir, UseShellExecute = true });
                }
                return 0;
            }
            catch (Exception ex)
            {
                if (!quiet)
                {
                    MessageBox.Show("Installation failed:\n" + ex.Message, "Sift Installer", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                return 1;
            }
        }

        private static int Uninstall(string installDir)
        {
            try
            {
                StopRunningSift();
                try { File.Delete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Sift.lnk")); } catch { }
                try { File.Delete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Sift.lnk")); } catch { }
                try { Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false); } catch { }
                if (Directory.Exists(installDir))
                {
                    // Schedule removal via cmd after process exits
                    Process.Start(new ProcessStartInfo("cmd.exe", $"/c timeout /t 2 >nul & rmdir /s /q \"{installDir}\"")
                    {
                        CreateNoWindow = true,
                        UseShellExecute = false
                    });
                }
                MessageBox.Show("Sift has been uninstalled cleanly.", "Sift Uninstaller", MessageBoxButton.OK, MessageBoxImage.Information);
                return 0;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Uninstall error:\n" + ex.Message, "Sift Uninstaller", MessageBoxButton.OK, MessageBoxImage.Error);
                return 1;
            }
        }

        private static void StopRunningSift()
        {
            foreach (var p in Process.GetProcessesByName("Sift"))
            {
                try { p.Kill(); p.WaitForExit(2000); } catch { }
            }
        }

        private static void CreateShortcut(string shortcutPath, string targetPath, string workingDir, string description)
        {
            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return;
                dynamic shell = Activator.CreateInstance(shellType);
                dynamic lnk = shell.CreateShortcut(shortcutPath);
                lnk.TargetPath = targetPath;
                lnk.WorkingDirectory = workingDir;
                lnk.Description = description;
                lnk.Save();
            }
            catch { }
        }

        private static void RegisterUninstall(string installDir, string exePath, string setupDest)
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(UninstallKey))
                {
                    if (key == null) return;
                    key.SetValue("DisplayName", "Sift Browser");
                    key.SetValue("DisplayVersion", "1.1.0");
                    key.SetValue("Publisher", "Akshant Saini");
                    key.SetValue("InstallLocation", installDir);
                    key.SetValue("DisplayIcon", exePath);
                    key.SetValue("UninstallString", $"\"{setupDest}\" --uninstall");
                    key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                }
            }
            catch { }
        }
    }
}
