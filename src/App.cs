using System;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using Sift.Core;
using Sift.Models;
using Sift.UI;

namespace Sift
{
    public static class Program
    {
        private const string MutexName = "SiftBrowserSingleInstanceMutex";
        private const string PipeName = "SiftBrowserOpenUrlPipe";

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [STAThread]
        public static void Main(string[] args)
        {
            string startupUrl = args != null && args.Length > 0 ? args[0] : null;
            bool createdNew;
            Mutex mutex = new Mutex(true, MutexName, out createdNew);

            if (!createdNew)
            {
                if (ForwardUrlToRunningInstance(startupUrl))
                {
                    try { mutex.Dispose(); } catch { }
                    return;
                }
                // Existing instance was mid-exit or unresponsive; acquire briefly and continue
                try { createdNew = mutex.WaitOne(1200); } catch (AbandonedMutexException) { createdNew = true; }
            }

            try
            {
                var app = new Application
                {
                    ShutdownMode = ShutdownMode.OnMainWindowClose
                };
                app.DispatcherUnhandledException += (_, ex) =>
                {
                    try { File.WriteAllText(JsonStore.FilePath("crash.log"), ex.Exception.ToString()); } catch { }
                    MessageBox.Show(ex.Exception.ToString(), "Sift Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    ex.Handled = true;
                };
                AppDomain.CurrentDomain.UnhandledException += (_, ex) =>
                {
                    try { File.WriteAllText(JsonStore.FilePath("crash.log"), Convert.ToString(ex.ExceptionObject)); } catch { }
                };

                var manager = new BrowserManager();
                manager.Initialize();

                string pendingLittleUrl = null;
                if (!string.IsNullOrWhiteSpace(startupUrl))
                {
                    var uri = AddressParser.TryParseAddress(startupUrl);
                    string targetUrl = uri != null ? uri.AbsoluteUri : startupUrl;
                    if (manager.Settings.OpenExternalLinksInLittleWindow)
                    {
                        pendingLittleUrl = targetUrl;
                    }
                    else
                    {
                        manager.NewTab(targetUrl, false, true);
                    }
                }

                var win = new MainWindow(manager);
                app.MainWindow = win;
                if (!string.IsNullOrEmpty(pendingLittleUrl))
                {
                    win.Dispatcher.BeginInvoke(new Action(() => win.OpenLittlePopupWindow(pendingLittleUrl)));
                }
                StartPipeListener(win, manager);
                app.Run(win);
            }
            finally
            {
                try { if (createdNew) mutex.ReleaseMutex(); } catch { }
                try { mutex.Dispose(); } catch { }
            }
        }

        private static bool ForwardUrlToRunningInstance(string url)
        {
            try
            {
                using (var client = new NamedPipeClientStream(".", PipeName, PipeDirection.InOut))
                {
                    client.Connect(700);
                    var sw = new StreamWriter(client) { AutoFlush = true };
                    var sr = new StreamReader(client);
                    sw.WriteLine(url ?? "");
                    var ackTask = Task.Run(() => sr.ReadLine());
                    if (!ackTask.Wait(1500)) return false;
                    return string.Equals(ackTask.Result, "OK", StringComparison.Ordinal);
                }
            }
            catch
            {
                return false;
            }
        }

        private static void StartPipeListener(MainWindow win, BrowserManager manager)
        {
            var thread = new Thread(() =>
            {
                while (!win.IsClosed)
                {
                    try
                    {
                        using (var server = new NamedPipeServerStream(PipeName, PipeDirection.InOut))
                        {
                            server.WaitForConnection();
                            var sr = new StreamReader(server);
                            var sw = new StreamWriter(server) { AutoFlush = true };
                            string line = sr.ReadLine();

                            if (win.IsClosed)
                            {
                                try { sw.WriteLine("DEAD"); } catch { }
                                break;
                            }

                            var done = new ManualResetEventSlim(false);
                            bool accepted = false;
                            win.Dispatcher.BeginInvoke(new Action(() =>
                            {
                                try
                                {
                                    if (!win.IsClosed)
                                    {
                                        if (!string.IsNullOrWhiteSpace(line))
                                        {
                                            var uri = AddressParser.TryParseAddress(line.Trim());
                                            string targetUrl = uri != null ? uri.AbsoluteUri : line.Trim();
                                            if (manager.Settings.OpenExternalLinksInLittleWindow)
                                                win.OpenLittlePopupWindow(targetUrl);
                                            else
                                                manager.NewTab(targetUrl, false, true);
                                        }
                                        if (win.WindowState == WindowState.Minimized) win.WindowState = WindowState.Normal;
                                        if (!win.IsVisible) win.Show();
                                        win.Activate();
                                        var hwnd = new WindowInteropHelper(win).Handle;
                                        if (hwnd != IntPtr.Zero)
                                        {
                                            ShowWindow(hwnd, win.WindowState == WindowState.Maximized ? 3 : 9);
                                            SetForegroundWindow(hwnd);
                                        }
                                        accepted = true;
                                    }
                                }
                                finally
                                {
                                    done.Set();
                                }
                            }));

                            done.Wait(800);
                            sw.WriteLine(accepted ? "OK" : "DEAD");
                        }
                    }
                    catch
                    {
                        Thread.Sleep(200);
                    }
                }
            })
            {
                IsBackground = true
            };
            thread.Start();
        }
    }
}
