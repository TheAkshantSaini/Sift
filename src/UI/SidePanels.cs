using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using Sift.Core;
using Sift.Models;

namespace Sift.UI
{
    public enum PanelKind
    {
        Bookmarks,
        History,
        Downloads,
        Passwords,
        HiddenElements,
        SiteStyle,
        Extensions,
        Import,
        Archived,
        Settings
    }

    /// <summary>
    /// Airspace-free drawer/modal window for Bookmarks, History, Downloads,
    /// Passwords Vault, Hidden Elements, Site Styles, Extensions Hub,
    /// Browser Importer, Archived Tabs, and Settings.
    /// </summary>
    public sealed class SidePanelsWindow : OverlayWindow
    {
        private readonly BrowserManager _manager;
        private readonly WebPaneHost _host;
        private readonly Border _card;
        private readonly WrapPanel _navBar;
        private readonly TextBlock _titleLabel;
        private readonly ScrollViewer _scroll;
        private readonly StackPanel _body;
        private readonly TextBox _searchBox;
        private readonly Border _searchWrap;
        private PanelKind _activeKind;
        private string _searchQuery = "";
        private string _revealedCredId;
        private string _currentHost = "";

        public event Action<string> NavigateUrlRequested;
        public event Action SettingsChanged;
        public event Action HiddenElementsChanged;
        public event Action SiteStylesChanged;
        public event Action<ExtensionsHub.ExtensionDef, bool> ExtensionToggled;
        public event Action<ExtensionsHub.ExtensionDef> ExtensionLaunchRequested;
        public event Action<bool> AgentControlToggled;
        public event Action<string> CreateProfileRequested;

        public SidePanelsWindow(Window owner, BrowserManager manager, WebPaneHost host) : base(owner)
        {
            _manager = manager;
            _host = host;

            var outer = new Grid();
            var dim = new Border { Background = ThemeManager.Frozen(Color.FromArgb(95, 0, 0, 0)) };
            dim.MouseLeftButtonDown += (_, __) => Hide();
            outer.Children.Add(dim);

            var layout = new DockPanel { LastChildFill = true };

            var header = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            _titleLabel = new TextBlock
            {
                FontFamily = UiKit.UiFont,
                FontSize = 18,
                FontWeight = FontWeights.SemiBold,
                Foreground = ThemeManager.InkBrush,
                VerticalAlignment = VerticalAlignment.Center
            };
            header.Children.Add(_titleLabel);

            var closeBtn = UiKit.MakeIconButton(Icons.Close, "Close (Esc)", () => Hide(), 28, 12);
            closeBtn.HorizontalAlignment = HorizontalAlignment.Right;
            header.Children.Add(closeBtn);
            DockPanel.SetDock(header, Dock.Top);
            layout.Children.Add(header);

            _navBar = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
            DockPanel.SetDock(_navBar, Dock.Top);
            layout.Children.Add(_navBar);

            _searchBox = new TextBox
            {
                FontFamily = UiKit.UiFont,
                FontSize = 13,
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                Foreground = ThemeManager.InkBrush,
                CaretBrush = ThemeManager.InkBrush
            };
            _searchBox.TextChanged += (_, __) =>
            {
                _searchQuery = _searchBox.Text.Trim();
                RenderBody();
            };
            _searchWrap = new Border
            {
                Height = 34,
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(10, 4, 10, 4),
                Margin = new Thickness(0, 0, 0, 12),
                Background = ThemeManager.WashBrush,
                Child = _searchBox
            };
            DockPanel.SetDock(_searchWrap, Dock.Top);
            layout.Children.Add(_searchWrap);

            _body = new StackPanel { Orientation = Orientation.Vertical };
            _scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = _body
            };
            layout.Children.Add(_scroll);

            _card = new Border
            {
                Width = 600,
                Height = 620,
                Padding = new Thickness(22),
                CornerRadius = new CornerRadius(16),
                Background = ThemeManager.GlassCardBrush,
                BorderBrush = ThemeManager.GlassBorderBrush,
                BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Child = layout
            };
            outer.Children.Add(_card);
            Content = outer;

            _manager.DownloadsChanged += () =>
            {
                if (IsVisible && _activeKind == PanelKind.Downloads)
                {
                    Dispatcher.BeginInvoke(new Action(RenderBody));
                }
            };
        }

        public void OpenPanel(PanelKind kind, string activeUrl = "")
        {
            _activeKind = kind;
            _currentHost = CurtainHider.NormalizeHost(activeUrl);
            _searchQuery = "";
            _searchBox.Text = "";
            _revealedCredId = null;
            SyncToOwnerBounds();
            RenderNav();
            RenderBody();
            Show();
            Activate();
            Motion.ScaleFadeIn(_card, 0.96, 6, Motion.StandardMs);
        }

        private void RenderNav()
        {
            ApplyGlassCardStyle(_card, 16);
            _titleLabel.Foreground = ThemeManager.InkBrush;
            _searchWrap.Background = ThemeManager.WashBrush;
            _searchBox.Foreground = ThemeManager.InkBrush;
            _searchBox.CaretBrush = ThemeManager.InkBrush;

            _navBar.Children.Clear();
            var tabs = new (PanelKind kind, string label)[]
            {
                (PanelKind.Bookmarks, "Bookmarks"),
                (PanelKind.History, "History"),
                (PanelKind.Downloads, "Downloads"),
                (PanelKind.Passwords, "Passwords"),
                (PanelKind.HiddenElements, "Hidden"),
                (PanelKind.SiteStyle, "Site Style"),
                (PanelKind.Extensions, "Extensions"),
                (PanelKind.Archived, "Archived"),
                (PanelKind.Import, "Import"),
                (PanelKind.Settings, "Settings")
            };
            foreach (var (kind, label) in tabs)
            {
                bool active = kind == _activeKind;
                var tb = new TextBlock
                {
                    Text = label,
                    FontFamily = UiKit.UiFont,
                    FontSize = 12,
                    FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal,
                    Foreground = active ? ThemeManager.InkBrush : ThemeManager.MutedBrush
                };
                var pill = new Border
                {
                    CornerRadius = new CornerRadius(7),
                    Padding = new Thickness(9, 5, 9, 5),
                    Margin = new Thickness(0, 0, 4, 4),
                    Background = active ? ThemeManager.WashBrush : Brushes.Transparent,
                    Cursor = Cursors.Hand,
                    Child = tb
                };
                pill.MouseLeftButtonUp += (_, __) => { _activeKind = kind; _searchBox.Text = ""; RenderNav(); RenderBody(); };
                _navBar.Children.Add(pill);
            }
        }

        private void RenderBody()
        {
            _body.Children.Clear();
            bool showSearch = _activeKind == PanelKind.Bookmarks || _activeKind == PanelKind.History || _activeKind == PanelKind.Passwords || _activeKind == PanelKind.Extensions;
            _searchWrap.Visibility = showSearch ? Visibility.Visible : Visibility.Collapsed;

            switch (_activeKind)
            {
                case PanelKind.Bookmarks:
                    _titleLabel.Text = $"Bookmarks ({_manager.ActiveProfile.Name})";
                    RenderBookmarks();
                    break;
                case PanelKind.History:
                    _titleLabel.Text = $"History ({_manager.ActiveProfile.Name})";
                    RenderHistory();
                    break;
                case PanelKind.Downloads:
                    _titleLabel.Text = "Downloads";
                    RenderDownloads();
                    break;
                case PanelKind.Passwords:
                    _titleLabel.Text = "Passwords";
                    RenderPasswords();
                    break;
                case PanelKind.HiddenElements:
                    _titleLabel.Text = string.IsNullOrEmpty(_currentHost) ? "Hidden Elements" : "Hidden on " + _currentHost;
                    RenderHiddenElements();
                    break;
                case PanelKind.SiteStyle:
                    _titleLabel.Text = string.IsNullOrEmpty(_currentHost) ? "Site Styles" : "Style for " + _currentHost;
                    RenderSiteStyle();
                    break;
                case PanelKind.Extensions:
                    _titleLabel.Text = "Extensions Hub";
                    RenderExtensions();
                    break;
                case PanelKind.Archived:
                    _titleLabel.Text = "Archived Tabs";
                    RenderArchivedTabs();
                    break;
                case PanelKind.Import:
                    _titleLabel.Text = "Bring Things Over";
                    RenderImporter();
                    break;
                case PanelKind.Settings:
                    _titleLabel.Text = "Settings";
                    RenderSettings();
                    break;
            }
        }

        private void RenderBookmarks()
        {
            var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            bar.Children.Add(UiKit.MakePillButton("Import HTML...", () =>
            {
                var dlg = new OpenFileDialog { Filter = "Bookmarks HTML (*.html;*.htm)|*.html;*.htm" };
                if (dlg.ShowDialog(this) == true)
                {
                    int n = _manager.ImportBookmarksHtml(dlg.FileName);
                    MessageBox.Show(this, $"Imported {n} bookmarks.", "Sift", MessageBoxButton.OK, MessageBoxImage.Information);
                    RenderBody();
                }
            }));
            _body.Children.Add(bar);

            string q = _searchQuery.ToLowerInvariant();
            var items = _manager.Bookmarks.Where(b =>
                string.IsNullOrEmpty(q) ||
                (b.Title ?? "").ToLowerInvariant().Contains(q) ||
                (b.Url ?? "").ToLowerInvariant().Contains(q)).ToList();

            if (items.Count == 0)
            {
                AddEmptyHint("No bookmarks yet. Press Ctrl+Shift+B on any page to bookmark it.");
                return;
            }

            foreach (var b in items)
            {
                string sub = string.IsNullOrEmpty(b.Folder) ? AddressParser.Pretty(b.Url) : $"{b.Folder} · {AddressParser.Pretty(b.Url)}";
                AddItemRow(b.Title, sub,
                    () => { NavigateUrlRequested?.Invoke(b.Url); Hide(); },
                    () => { _manager.RemoveBookmark(b.Id); RenderBody(); });
            }
        }

        private void RenderHistory()
        {
            var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            bar.Children.Add(UiKit.MakePillButton("Clear All History", () =>
            {
                _manager.ClearHistory();
                RenderBody();
            }));
            _body.Children.Add(bar);

            string q = _searchQuery.ToLowerInvariant();
            var items = _manager.History.Where(h =>
                string.IsNullOrEmpty(q) ||
                (h.Title ?? "").ToLowerInvariant().Contains(q) ||
                (h.Url ?? "").ToLowerInvariant().Contains(q)).Take(120).ToList();

            if (items.Count == 0) { AddEmptyHint("No browsing history."); return; }

            foreach (var h in items)
            {
                var when = new DateTime(h.VisitedUtcTicks, DateTimeKind.Utc).ToLocalTime().ToString("MMM d, HH:mm");
                AddItemRow(h.Title, $"{AddressParser.Pretty(h.Url)} · {when}",
                    () => { NavigateUrlRequested?.Invoke(h.Url); Hide(); },
                    null);
            }
        }

        private void RenderDownloads()
        {
            if (_manager.Downloads.Count == 0) { AddEmptyHint("No downloads in this session."); return; }

            var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            bar.Children.Add(UiKit.MakePillButton("Clear Completed", () =>
            {
                _manager.Downloads.RemoveAll(d => d.State != "InProgress" && d.State != "Paused");
                RenderBody();
            }));
            _body.Children.Add(bar);

            foreach (var d in _manager.Downloads.ToList())
            {
                var row = new Grid();
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var info = new StackPanel { Orientation = Orientation.Vertical };
                info.Children.Add(new TextBlock { Text = d.FileName, FontFamily = UiKit.UiFont, FontSize = 13, FontWeight = FontWeights.Medium, Foreground = ThemeManager.InkBrush });
                string sizeText = d.TotalBytes > 0 ? $"{FormatBytes(d.BytesReceived)} / {FormatBytes(d.TotalBytes)}" : FormatBytes(d.BytesReceived);
                info.Children.Add(new TextBlock { Text = $"{d.State} · {sizeText}", FontFamily = UiKit.UiFont, FontSize = 11.5, Foreground = ThemeManager.MutedBrush });
                row.Children.Add(info);

                var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                if (d.State == "InProgress")
                {
                    actions.Children.Add(UiKit.MakePillButton("Pause", () => _host.PauseDownload(d.Id), false, 24));
                    actions.Children.Add(new Border { Width = 4 });
                    actions.Children.Add(UiKit.MakePillButton("Cancel", () => _host.CancelDownload(d.Id), false, 24));
                }
                else if (d.State == "Paused" && d.CanResume)
                {
                    actions.Children.Add(UiKit.MakePillButton("Resume", () => _host.ResumeDownload(d.Id), true, 24));
                }
                else if (d.State == "Completed" && File.Exists(d.ResultFilePath))
                {
                    actions.Children.Add(UiKit.MakePillButton("Open", () => Process.Start(new ProcessStartInfo(d.ResultFilePath) { UseShellExecute = true }), false, 24));
                    actions.Children.Add(new Border { Width = 4 });
                    actions.Children.Add(UiKit.MakePillButton("Folder", () => Process.Start("explorer.exe", $"/select,\"{d.ResultFilePath}\""), false, 24));
                }
                Grid.SetColumn(actions, 1);
                row.Children.Add(actions);

                _body.Children.Add(new Border
                {
                    CornerRadius = new CornerRadius(9),
                    Padding = new Thickness(10, 8, 10, 8),
                    Margin = new Thickness(0, 0, 0, 4),
                    Background = ThemeManager.HoverBrush,
                    Child = row
                });
            }
        }

        private void RenderPasswords()
        {
            var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            bar.Children.Add(UiKit.MakePillButton("Import CSV...", () =>
            {
                var dlg = new OpenFileDialog { Filter = "Browser Passwords CSV (*.csv)|*.csv" };
                if (dlg.ShowDialog(this) == true)
                {
                    int n = VaultStore.ImportCsv(dlg.FileName);
                    MessageBox.Show(this, $"Imported {n} passwords encrypted via Windows DPAPI.", "Sift Vault", MessageBoxButton.OK, MessageBoxImage.Information);
                    RenderBody();
                }
            }));
            bar.Children.Add(new Border { Width = 8 });
            bar.Children.Add(new TextBlock
            {
                Text = "DPAPI encrypted · Passkeys use Windows Hello",
                FontFamily = UiKit.UiFont,
                FontSize = 11.5,
                Foreground = ThemeManager.MutedBrush,
                VerticalAlignment = VerticalAlignment.Center
            });
            _body.Children.Add(bar);

            string q = _searchQuery.ToLowerInvariant();
            var list = VaultStore.ListAll().Where(c =>
                string.IsNullOrEmpty(q) ||
                c.Host.ToLowerInvariant().Contains(q) ||
                c.Username.ToLowerInvariant().Contains(q)).ToList();

            if (list.Count == 0) { AddEmptyHint("No saved passwords yet. Sign in on any site or import a CSV."); return; }

            foreach (var c in list)
            {
                bool revealed = _revealedCredId == c.Id;
                string secret = revealed ? (VaultStore.GetSecret(c.Host, c.Username) ?? "") : "••••••••";

                var row = new Grid();
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var info = new StackPanel { Orientation = Orientation.Vertical };
                info.Children.Add(new TextBlock { Text = c.Host, FontFamily = UiKit.UiFont, FontSize = 13, FontWeight = FontWeights.Medium, Foreground = ThemeManager.InkBrush });
                info.Children.Add(new TextBlock { Text = (string.IsNullOrEmpty(c.Username) ? "(no username)" : c.Username) + " · " + secret, FontFamily = revealed ? UiKit.MonoFont : UiKit.UiFont, FontSize = 11.5, Foreground = ThemeManager.MutedBrush });
                row.Children.Add(info);

                var btns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                btns.Children.Add(UiKit.MakePillButton(revealed ? "Hide" : "Reveal", () =>
                {
                    if (!revealed && _manager.Settings.RequireWindowsHelloForVault)
                    {
                        if (!WindowsAuth.PromptWindowsVerification(this, $"Verify your identity to view the password for {c.Host}"))
                            return;
                    }
                    _revealedCredId = revealed ? null : c.Id;
                    RenderBody();
                }, false, 24));
                btns.Children.Add(new Border { Width = 4 });
                btns.Children.Add(UiKit.MakePillButton("Copy", () =>
                {
                    if (_manager.Settings.RequireWindowsHelloForVault &&
                        !WindowsAuth.PromptWindowsVerification(this, $"Verify your identity to copy the password for {c.Host}"))
                        return;
                    string pw = VaultStore.GetSecret(c.Host, c.Username);
                    if (!string.IsNullOrEmpty(pw)) Clipboard.SetText(pw);
                }, false, 24));
                btns.Children.Add(new Border { Width = 4 });
                btns.Children.Add(UiKit.MakeIconButton(Icons.Trash, "Delete", () => { VaultStore.Remove(c.Host, c.Username); RenderBody(); }, 24, 12));
                Grid.SetColumn(btns, 1);
                row.Children.Add(btns);

                _body.Children.Add(new Border
                {
                    CornerRadius = new CornerRadius(9),
                    Padding = new Thickness(10, 8, 10, 8),
                    Margin = new Thickness(0, 0, 0, 4),
                    Background = ThemeManager.HoverBrush,
                    Child = row
                });
            }
        }

        private void RenderHiddenElements()
        {
            if (string.IsNullOrEmpty(_currentHost))
            {
                AddEmptyHint("Open a website to inspect or manage hidden elements on that site.");
                return;
            }
            var rules = _manager.Curtain.GetRules(_currentHost);
            if (rules.Count == 0)
            {
                AddEmptyHint($"No elements hidden on {_currentHost}. Press Ctrl+Shift+H on a page to hide clutter.");
                return;
            }

            var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            bar.Children.Add(UiKit.MakePillButton("Restore All on Site", () =>
            {
                _manager.Curtain.RestoreAll(_currentHost);
                HiddenElementsChanged?.Invoke();
                RenderBody();
            }));
            _body.Children.Add(bar);

            foreach (var r in rules)
            {
                AddItemRow(r.Label, $"{r.Selector} · {r.Note}", null, () =>
                {
                    _manager.Curtain.Restore(_currentHost, r.Selector);
                    HiddenElementsChanged?.Invoke();
                    RenderBody();
                });
            }
        }

        private void RenderSiteStyle()
        {
            if (!string.IsNullOrEmpty(_currentHost))
            {
                AddEmptyHint($"Custom CSS injected before first paint on {_currentHost}:");
                var cssBox = new TextBox
                {
                    Text = _manager.SiteStyles.GetCss(_currentHost),
                    AcceptsReturn = true,
                    Height = 160,
                    FontFamily = UiKit.MonoFont,
                    FontSize = 12,
                    Padding = new Thickness(10),
                    Background = ThemeManager.WashBrush,
                    Foreground = ThemeManager.InkBrush,
                    CaretBrush = ThemeManager.InkBrush,
                    BorderBrush = ThemeManager.HairlineBrush,
                    BorderThickness = new Thickness(1),
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto
                };
                _body.Children.Add(cssBox);

                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 16) };
                row.Children.Add(UiKit.MakePillButton("Apply & Save Style", () =>
                {
                    _manager.SiteStyles.SetCss(_currentHost, cssBox.Text);
                    SiteStylesChanged?.Invoke();
                    RenderBody();
                }, true, 28));
                row.Children.Add(new Border { Width = 8 });
                row.Children.Add(UiKit.MakePillButton("Clear Style", () =>
                {
                    _manager.SiteStyles.SetCss(_currentHost, "");
                    SiteStylesChanged?.Invoke();
                    RenderBody();
                }, false, 28));
                _body.Children.Add(row);
            }
            else
            {
                AddEmptyHint("Open a website to write custom CSS for that site.");
            }

            var allStyles = _manager.SiteStyles.All();
            if (allStyles.Count > 0)
            {
                AddSectionHeader("All Styled Sites");
                foreach (var kv in allStyles)
                {
                    AddItemRow(kv.Key, kv.Value.Replace("\n", " "), null, () =>
                    {
                        _manager.SiteStyles.SetCss(kv.Key, "");
                        SiteStylesChanged?.Invoke();
                        RenderBody();
                    });
                }
            }
        }

        private void RenderArchivedTabs()
        {
            if (_manager.ArchivedTabs.Count == 0)
            {
                AddEmptyHint("No archived tabs yet. Tabs closed automatically after your chosen idle period appear here.");
                return;
            }

            var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            bar.Children.Add(UiKit.MakePillButton("Clear Archive", () =>
            {
                _manager.ArchivedTabs.Clear();
                _manager.SaveArchivedTabs();
                RenderBody();
            }));
            _body.Children.Add(bar);

            foreach (var entry in _manager.ArchivedTabs.ToList())
            {
                var when = new DateTime(entry.ArchivedUtcTicks, DateTimeKind.Utc).ToLocalTime().ToString("MMM d, HH:mm");
                AddItemRow(entry.Title, $"{AddressParser.Pretty(entry.Url)} · archived {when}", () =>
                {
                    _manager.RestoreArchivedTab(entry);
                    Hide();
                }, () =>
                {
                    _manager.ArchivedTabs.Remove(entry);
                    _manager.SaveArchivedTabs();
                    RenderBody();
                });
            }
        }

        private void RenderImporter()
        {
            AddEmptyHint("Auto-detected Windows browsers on this PC (imports bookmarks, and Arc spaces/pins):");
            var sources = ImporterService.DetectInstalledBrowsers();
            if (sources.Count == 0)
            {
                AddEmptyHint("No other browser profiles detected automatically.");
            }
            else
            {
                foreach (var src in sources)
                {
                    var row = new Grid();
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                    var info = new StackPanel { Orientation = Orientation.Vertical };
                    info.Children.Add(new TextBlock { Text = src.Name, FontFamily = UiKit.UiFont, FontSize = 13, FontWeight = FontWeights.Medium, Foreground = ThemeManager.InkBrush });
                    info.Children.Add(new TextBlock { Text = src.ProfilePath, FontFamily = UiKit.UiFont, FontSize = 11, Foreground = ThemeManager.MutedBrush, TextTrimming = TextTrimming.CharacterEllipsis });
                    row.Children.Add(info);

                    var btn = UiKit.MakePillButton("Import", () =>
                    {
                        var res = ImporterService.ImportFromBrowser(src, _manager);
                        MessageBox.Show(this,
                            $"Imported from {src.Name}: {res.BookmarksAdded} bookmarks, {res.SpacesAdded} spaces.",
                            "Bring Things Over", MessageBoxButton.OK, MessageBoxImage.Information);
                        SettingsChanged?.Invoke();
                    }, true, 26);
                    Grid.SetColumn(btn, 1);
                    row.Children.Add(btn);

                    _body.Children.Add(new Border
                    {
                        CornerRadius = new CornerRadius(9),
                        Padding = new Thickness(10, 8, 10, 8),
                        Margin = new Thickness(0, 0, 0, 6),
                        Background = ThemeManager.HoverBrush,
                        Child = row
                    });
                }
            }

            AddSectionHeader("Manual File Import");
            var rowManual = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
            rowManual.Children.Add(UiKit.MakePillButton("Import Bookmarks HTML...", () =>
            {
                var dlg = new OpenFileDialog { Filter = "HTML Bookmarks (*.html;*.htm)|*.html;*.htm" };
                if (dlg.ShowDialog(this) == true)
                {
                    int n = _manager.ImportBookmarksHtml(dlg.FileName);
                    MessageBox.Show(this, $"Imported {n} bookmarks.", "Sift", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }));
            rowManual.Children.Add(new Border { Width = 8 });
            rowManual.Children.Add(UiKit.MakePillButton("Import Passwords CSV...", () =>
            {
                var dlg = new OpenFileDialog { Filter = "CSV (*.csv)|*.csv" };
                if (dlg.ShowDialog(this) == true)
                {
                    int n = VaultStore.ImportCsv(dlg.FileName);
                    MessageBox.Show(this, $"Imported {n} passwords.", "Sift Vault", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }));
            _body.Children.Add(rowManual);
        }

        private void RenderExtensions()
        {
            var s = _manager.Settings;
            int activeCount = ExtensionsHub.CountEnabled(s);

            var topBar = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 0, 0, 10) };
            var status = new TextBlock
            {
                Text = $"{activeCount} of {ExtensionsHub.All.Count} built-in extensions active · 0 KB idle footprint",
                FontFamily = UiKit.UiFont,
                FontSize = 12,
                Foreground = ThemeManager.MutedBrush,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(status, Dock.Left);
            topBar.Children.Add(status);

            var actionRow = new StackPanel { Orientation = Orientation.Horizontal };
            if (activeCount > 0)
            {
                actionRow.Children.Add(UiKit.MakePillButton("Turn All Off", () =>
                {
                    foreach (var ext in ExtensionsHub.All)
                    {
                        if (ExtensionsHub.IsEnabled(ext.Id, s))
                        {
                            ExtensionsHub.SetEnabled(ext.Id, false, s);
                            ExtensionToggled?.Invoke(ext, false);
                        }
                    }
                    _manager.SaveSettings();
                    RenderBody();
                }));
                actionRow.Children.Add(new Border { Width = 6 });
            }
            actionRow.Children.Add(UiKit.MakePillButton("Unpacked Chrome...", () =>
            {
                _activeKind = PanelKind.Settings;
                _searchBox.Text = "";
                RenderNav();
                RenderBody();
            }));
            DockPanel.SetDock(actionRow, Dock.Right);
            topBar.Children.Add(actionRow);
            _body.Children.Add(topBar);

            string q = (_searchQuery ?? "").ToLowerInvariant();
            var list = ExtensionsHub.All.Where(e =>
                string.IsNullOrEmpty(q) ||
                e.Name.ToLowerInvariant().Contains(q) ||
                e.Description.ToLowerInvariant().Contains(q) ||
                e.Category.ToLowerInvariant().Contains(q)).ToList();

            if (list.Count == 0)
            {
                AddEmptyHint("No extensions match your search.");
                return;
            }

            foreach (var ext in list)
            {
                bool on = ExtensionsHub.IsEnabled(ext.Id, s);
                var captured = ext;

                var card = new Border
                {
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(12, 10, 12, 10),
                    Margin = new Thickness(0, 0, 0, 6),
                    Background = on ? ThemeManager.GlassWashBrush : ThemeManager.WashBrush,
                    BorderBrush = on ? ThemeManager.AccentBrush : ThemeManager.GlassBorderBrush,
                    BorderThickness = new Thickness(1)
                };

                var row = new Grid();
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var iconBadge = new Border
                {
                    Width = 34,
                    Height = 34,
                    CornerRadius = new CornerRadius(9),
                    Background = ThemeManager.GlassHoverBrush,
                    Margin = new Thickness(0, 0, 10, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock
                    {
                        Text = ext.Icon,
                        FontSize = 16,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                };
                row.Children.Add(iconBadge);

                var info = new StackPanel { Orientation = Orientation.Vertical, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
                var titleRow = new StackPanel { Orientation = Orientation.Horizontal };
                titleRow.Children.Add(new TextBlock
                {
                    Text = ext.Name,
                    FontFamily = UiKit.UiFont,
                    FontSize = 13,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = ThemeManager.InkBrush,
                    VerticalAlignment = VerticalAlignment.Center
                });
                titleRow.Children.Add(new Border
                {
                    CornerRadius = new CornerRadius(5),
                    Padding = new Thickness(6, 1, 6, 1),
                    Margin = new Thickness(8, 0, 0, 0),
                    Background = ThemeManager.GlassHoverBrush,
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock
                    {
                        Text = ext.Category,
                        FontFamily = UiKit.UiFont,
                        FontSize = 10,
                        Foreground = ThemeManager.MutedBrush
                    }
                });
                info.Children.Add(titleRow);
                info.Children.Add(new TextBlock
                {
                    Text = ext.Description,
                    FontFamily = UiKit.UiFont,
                    FontSize = 11.5,
                    Foreground = ThemeManager.MutedBrush,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 3, 0, 0)
                });
                Grid.SetColumn(info, 1);
                row.Children.Add(info);

                var rightCtrl = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                if (on && ext.HasLauncher)
                {
                    var openBtn = UiKit.MakePillButton("Open", () =>
                    {
                        ExtensionLaunchRequested?.Invoke(captured);
                        Hide();
                    }, false, 24);
                    openBtn.Margin = new Thickness(0, 0, 8, 0);
                    rightCtrl.Children.Add(openBtn);
                }

                var togglePill = new Border
                {
                    Width = 38,
                    Height = 20,
                    CornerRadius = new CornerRadius(10),
                    Background = on ? ThemeManager.SafeBrush : ThemeManager.FaintBrush,
                    Cursor = Cursors.Hand,
                    ToolTip = on ? "Turn Off" : "Turn On",
                    Child = new Border
                    {
                        Width = 14,
                        Height = 14,
                        CornerRadius = new CornerRadius(7),
                        Background = ThemeManager.GroundBrush,
                        HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left,
                        Margin = new Thickness(3)
                    }
                };
                togglePill.MouseLeftButtonUp += (_, e) =>
                {
                    e.Handled = true;
                    bool next = !ExtensionsHub.IsEnabled(captured.Id, s);
                    ExtensionsHub.SetEnabled(captured.Id, next, s);
                    _manager.SaveSettings();
                    ExtensionToggled?.Invoke(captured, next);
                    RenderBody();
                };
                rightCtrl.Children.Add(togglePill);

                Grid.SetColumn(rightCtrl, 2);
                row.Children.Add(rightCtrl);
                card.Child = row;
                _body.Children.Add(card);
            }
        }

        private void RenderSettings()
        {
            var s = _manager.Settings;

            AddSectionHeader("Profiles & Folder Sync");
            var profRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 6) };
            foreach (var p in _manager.Profiles)
            {
                bool active = p.Id == _manager.ActiveProfile.Id;
                profRow.Children.Add(UiKit.MakePillButton($"{p.Badge} · {p.Name}", () =>
                {
                    _manager.SwitchProfile(p.Id);
                    SettingsChanged?.Invoke();
                    RenderBody();
                }, active, 26));
                profRow.Children.Add(new Border { Width = 6 });
            }
            profRow.Children.Add(UiKit.MakePillButton("+ Profile", () =>
            {
                CreateProfileRequested?.Invoke("Work");
                RenderBody();
            }, false, 26));
            _body.Children.Add(profRow);

            var syncRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 6) };
            syncRow.Children.Add(UiKit.MakePillButton("Choose Sync Folder...", () =>
            {
                using (var fbd = new System.Windows.Forms.FolderBrowserDialog())
                {
                    if (fbd.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    {
                        s.SyncFolderPath = fbd.SelectedPath;
                        _manager.SaveSettings();
                        RenderBody();
                    }
                }
            }, false, 26));
            syncRow.Children.Add(new Border { Width = 6 });
            syncRow.Children.Add(UiKit.MakePillButton("Sync Now", () =>
            {
                string msg = FolderSyncService.SyncNow(s.SyncFolderPath);
                MessageBox.Show(this, msg, "Folder Sync", MessageBoxButton.OK, MessageBoxImage.Information);
                SettingsChanged?.Invoke();
            }, true, 26));
            _body.Children.Add(syncRow);
            if (!string.IsNullOrEmpty(s.SyncFolderPath))
                AddEmptyHint("Sync folder: " + s.SyncFolderPath);

            AddSectionHeader("Appearance & Glass");
            AddEnumRow("Look", new[] { "System", "Light", "Dark" }, (int)s.Look, idx =>
            {
                s.Look = (LookMode)idx;
                ThemeManager.SetLook(s.Look);
                _manager.SaveSettings();
                SettingsChanged?.Invoke();
                RenderNav();
                RenderBody();
            });
            AddBoolRow("Glass (translucent Windows 11 Acrylic frame)", s.GlassWindow, v => { s.GlassWindow = v; _manager.SaveSettings(); SettingsChanged?.Invoke(); });
            AddBoolRow("Show tabs in left/right sidebar", s.SidebarMode, v => { s.SidebarMode = v; _manager.SaveSettings(); SettingsChanged?.Invoke(); });
            AddBoolRow("Sidebar on the right", s.SidebarSide == SidebarSide.Right, v => { s.SidebarSide = v ? SidebarSide.Right : SidebarSide.Left; _manager.SaveSettings(); SettingsChanged?.Invoke(); });
            AddBoolRow("Compact top strip", s.CompactTopStrip, v => { s.CompactTopStrip = v; _manager.SaveSettings(); SettingsChanged?.Invoke(); });
            AddBoolRow("Show bookmarks bar", s.BookmarksBarVisible, v => { s.BookmarksBarVisible = v; _manager.SaveSettings(); SettingsChanged?.Invoke(); });
            AddBoolRow("Show address domain on active tab", s.ShowAddressOnTab, v => { s.ShowAddressOnTab = v; _manager.SaveSettings(); SettingsChanged?.Invoke(); });
            AddBoolRow("Show unread counts on pins", s.CountsOnPins, v => { s.CountsOnPins = v; _manager.SaveSettings(); SettingsChanged?.Invoke(); });
            AddBoolRow("Show letters instead of site icons", s.ShowLettersInsteadOfIcons, v => { s.ShowLettersInsteadOfIcons = v; _manager.SaveSettings(); SettingsChanged?.Invoke(); });
            AddEnumRow("New Tab wall", new[] { "Clean Blank", "Warm Paper", "Soft Mist", "Dusk Horizon", "Solid Color", "Custom Picture" }, (int)s.NewTabTheme, idx =>
            {
                s.NewTabTheme = (NewTabThemeKind)idx;
                if (s.NewTabTheme == NewTabThemeKind.CustomImage)
                {
                    var dlg = new OpenFileDialog { Filter = "Images (*.png;*.jpg;*.jpeg;*.webp)|*.png;*.jpg;*.jpeg;*.webp" };
                    if (dlg.ShowDialog(this) == true) s.NewTabThemeImagePath = dlg.FileName;
                }
                _manager.SaveSettings();
                SettingsChanged?.Invoke();
            });

            AddSectionHeader("Tabs, Memory & Performance");
            AddEmptyHint($"Currently {_manager.SleepingTabCount} sleeping tab(s) · Active memory saver is {(s.AggressiveMemorySaver ? "ON" : "OFF")}.");
            AddBoolRow("Aggressive memory saver (Low memory target for background tabs)", s.AggressiveMemorySaver, v => { s.AggressiveMemorySaver = v; _manager.SaveSettings(); });
            AddBoolRow("Smooth scrolling (Chromium smooth scroll)", s.SmoothScrolling, v => { s.SmoothScrolling = v; _manager.SaveSettings(); });
            AddBoolRow("Low-resource 4K YouTube mode (GPU decode + strip heavy effects)", s.YouTubeEfficiencyMode, v => { s.YouTubeEfficiencyMode = v; _manager.SaveSettings(); SettingsChanged?.Invoke(); });
            AddEnumRow("Auto-close inactive tabs", new[] { "Never", "12 hours", "1 day", "1 week", "1 month" },
                Array.IndexOf(new[] { TabLifeMode.Never, TabLifeMode.HalfDay, TabLifeMode.Day, TabLifeMode.Week, TabLifeMode.Month }, s.TabAutoCloseLife),
                idx =>
                {
                    var modes = new[] { TabLifeMode.Never, TabLifeMode.HalfDay, TabLifeMode.Day, TabLifeMode.Week, TabLifeMode.Month };
                    s.TabAutoCloseLife = modes[Math.Max(0, idx)];
                    _manager.SaveSettings();
                });
            AddBoolRow("Auto-float video into Picture-in-Picture when leaving tab", s.AutoFloatVideoOnLeave, v => { s.AutoFloatVideoOnLeave = v; _manager.SaveSettings(); });
            AddBoolRow("Ctrl+Z reopens closed tab (outside text fields)", s.CtrlZReopensClosedTab, v => { s.CtrlZReopensClosedTab = v; _manager.SaveSettings(); });
            AddBoolRow("Back closes a tab opened by a link", s.SwipeBackClosesTab, v => { s.SwipeBackClosesTab = v; _manager.SaveSettings(); });
            AddBoolRow("Open links from other apps in a small window", s.OpenExternalLinksInLittleWindow, v => { s.OpenExternalLinksInLittleWindow = v; _manager.SaveSettings(); });
            AddEnumRow("Peek at link modifier", new[] { "Shift+Click", "Alt+Shift+Click", "Ctrl+Shift+Click" }, (int)s.PeekModifier, idx =>
            {
                s.PeekModifier = (PeekModifierKind)idx;
                _manager.SaveSettings();
            });
            AddBoolRow("Start with a fresh window (keep only pins & groups)", s.StartFresh, v => { s.StartFresh = v; _manager.SaveSettings(); });

            AddSectionHeader("Search, Privacy & Private DNS");
            AddEnumRow("Search Engine", Enum.GetNames(typeof(SearchEngineKind)), (int)s.SearchEngine, idx =>
            {
                s.SearchEngine = (SearchEngineKind)idx;
                _manager.SaveSettings();
                RenderBody();
            });
            if (s.SearchEngine == SearchEngineKind.Custom)
            {
                AddTextSettingRow("Custom engine template (%s)", s.CustomSearchTemplate, "https://example.com/search?q=%s", v =>
                {
                    s.CustomSearchTemplate = v;
                    _manager.SaveSettings();
                });
            }
            AddBoolRow("Show search engine suggestions as you type (opt-in)", s.SearchSuggestionsEnabled, v => { s.SearchSuggestionsEnabled = v; _manager.SaveSettings(); });
            AddEnumRow("Private DNS (DNS-over-HTTPS, applies on restart)", new[] { "Off (System)", "Cloudflare (1.1.1.1)", "Quad9 (9.9.9.9)", "AdGuard DNS", "Custom" }, (int)s.PrivateDns, idx =>
            {
                s.PrivateDns = (PrivateDnsMode)idx;
                _manager.SaveSettings();
                RenderBody();
            });
            if (s.PrivateDns == PrivateDnsMode.Custom)
            {
                AddTextSettingRow("Custom DoH endpoint", s.CustomDohTemplate, "https://dns.example.com/dns-query", v =>
                {
                    s.CustomDohTemplate = v;
                    _manager.SaveSettings();
                });
            }
            AddBoolRow("Try HTTPS first (auto-upgrade plain http links)", s.HttpsFirst, v => { s.HttpsFirst = v; _manager.SaveSettings(); });
            AddBoolRow("Block ads & trackers at network level", s.ShieldEnabled, v => { s.ShieldEnabled = v; _manager.SaveSettings(); SettingsChanged?.Invoke(); });
            AddBoolRow("Darken bright sites automatically in Dark mode", s.DuskEnabled, v => { s.DuskEnabled = v; _manager.SaveSettings(); SettingsChanged?.Invoke(); });
            AddBoolRow("Require Windows Hello / PIN before viewing or filling passwords", s.RequireWindowsHelloForVault, v => { s.RequireWindowsHelloForVault = v; _manager.SaveSettings(); });
            AddBoolRow("Reading mode follows window theme", s.ReaderFollowsTheme, v => { s.ReaderFollowsTheme = v; _manager.SaveSettings(); });

            AddSectionHeader("Site Search Shortcuts (type keyword + Space in Address Bar)");
            var kwBox = UiKit.MakeInputBox("Keyword (e.g. w)", 90);
            var nmBox = UiKit.MakeInputBox("Name", 110);
            var tplBox = UiKit.MakeInputBox("URL with %s (e.g. https://site.com/?q=%s)", 210);
            var scAddBar = new WrapPanel { Margin = new Thickness(0, 2, 0, 8) };
            scAddBar.Children.Add(kwBox);
            scAddBar.Children.Add(nmBox);
            scAddBar.Children.Add(tplBox);
            scAddBar.Children.Add(UiKit.MakePillButton("Add", () =>
            {
                string kw = kwBox.Text.Trim();
                string nm = string.IsNullOrWhiteSpace(nmBox.Text) ? kw : nmBox.Text.Trim();
                string tpl = SearchEngines.NormalizeTemplate(tplBox.Text);
                if (!string.IsNullOrEmpty(kw) && SearchEngines.IsValidTemplate(tpl))
                {
                    s.SiteShortcuts.RemoveAll(x => string.Equals(x.Keyword, kw, StringComparison.OrdinalIgnoreCase));
                    s.SiteShortcuts.Add(new SiteSearchShortcut { Keyword = kw, Name = nm, Template = tpl });
                    _manager.SaveSettings();
                    RenderBody();
                }
            }));
            _body.Children.Add(scAddBar);
            foreach (var sc in s.SiteShortcuts.ToList())
            {
                AddItemRow($"{sc.Keyword} · {sc.Name}", sc.Template, null, () =>
                {
                    s.SiteShortcuts.Remove(sc);
                    _manager.SaveSettings();
                    RenderBody();
                });
            }

            AddSectionHeader("Developer & Extensions");
            AddBoolRow("Let coding agents control Sift (local http://127.0.0.1:48723)", s.AllowCodingAgents, v =>
            {
                s.AllowCodingAgents = v;
                _manager.SaveSettings();
                AgentControlToggled?.Invoke(v);
            });
            var extBar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 8) };
            extBar.Children.Add(UiKit.MakePillButton("Load Unpacked Chrome Extension...", () =>
            {
                using (var fbd = new System.Windows.Forms.FolderBrowserDialog())
                {
                    if (fbd.ShowDialog() == System.Windows.Forms.DialogResult.OK && !string.IsNullOrEmpty(fbd.SelectedPath))
                    {
                        if (!s.ExtensionPaths.Contains(fbd.SelectedPath))
                        {
                            s.ExtensionPaths.Add(fbd.SelectedPath);
                            _manager.SaveSettings();
                            RenderBody();
                        }
                    }
                }
            }));
            _body.Children.Add(extBar);
            foreach (var ep in s.ExtensionPaths.ToList())
            {
                AddItemRow(Path.GetFileName(ep), ep, null, () =>
                {
                    s.ExtensionPaths.Remove(ep);
                    _manager.SaveSettings();
                    RenderBody();
                });
            }

            AddSectionHeader("About & Updates");
            _body.Children.Add(new TextBlock
            {
                Text = $"Sift for Windows v{UpdaterService.CurrentVersion} · {UpdaterService.GetBinarySignatureSummary()}",
                FontFamily = UiKit.UiFont,
                FontSize = 12,
                Foreground = ThemeManager.MutedBrush,
                Margin = new Thickness(0, 0, 0, 6)
            });
            AddTextSettingRow("Release feed (HTTPS JSON)", s.UpdateFeedUrl, "Optional https://.../latest.json", v =>
            {
                s.UpdateFeedUrl = v;
                _manager.SaveSettings();
            });
            var updStatus = new TextBlock
            {
                Text = "Manual opt-in update check only (no background telemetry).",
                FontFamily = UiKit.UiFont,
                FontSize = 11.5,
                Foreground = ThemeManager.MutedBrush,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(8, 4, 0, 0)
            };
            var updRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 10) };
            updRow.Children.Add(UiKit.MakePillButton("Check for Updates", async () =>
            {
                updStatus.Text = "Checking...";
                var res = await UpdaterService.CheckForUpdatesAsync(s.UpdateFeedUrl);
                updStatus.Text = res.StatusMessage;
                if (res.UpdateAvailable && !string.IsNullOrEmpty(res.DownloadUrl))
                {
                    NavigateUrlRequested?.Invoke(res.DownloadUrl);
                }
            }));
            updRow.Children.Add(updStatus);
            _body.Children.Add(updRow);
        }

        private void AddTextSettingRow(string label, string currentValue, string placeholder, Action<string> onSave)
        {
            var grid = new Grid { Margin = new Thickness(0, 4, 0, 4) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(190) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            grid.Children.Add(new TextBlock
            {
                Text = label,
                FontFamily = UiKit.UiFont,
                FontSize = 12,
                Foreground = ThemeManager.MutedBrush,
                VerticalAlignment = VerticalAlignment.Center
            });
            var box = UiKit.MakeInputBox(placeholder, 240);
            box.Text = currentValue ?? "";
            box.Width = double.NaN;
            box.HorizontalAlignment = HorizontalAlignment.Stretch;
            box.Margin = new Thickness(0, 0, 6, 0);
            Grid.SetColumn(box, 1);
            grid.Children.Add(box);

            var saveBtn = UiKit.MakePillButton("Save", () => onSave(box.Text.Trim()));
            Grid.SetColumn(saveBtn, 2);
            grid.Children.Add(saveBtn);
            _body.Children.Add(grid);
        }

        private void AddSectionHeader(string text)
        {
            _body.Children.Add(new TextBlock
            {
                Text = text,
                FontFamily = UiKit.UiFont,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = ThemeManager.InkBrush,
                Margin = new Thickness(0, 14, 0, 6)
            });
        }

        private void AddBoolRow(string label, bool val, Action<bool> onChange)
        {
            var grid = new Grid { Margin = new Thickness(0, 3, 0, 3), Cursor = Cursors.Hand };
            grid.Children.Add(new TextBlock { Text = label, FontFamily = UiKit.UiFont, FontSize = 12.5, Foreground = ThemeManager.InkBrush, VerticalAlignment = VerticalAlignment.Center });
            var pill = new Border
            {
                Width = 34,
                Height = 18,
                CornerRadius = new CornerRadius(9),
                Background = val ? ThemeManager.SafeBrush : ThemeManager.FaintBrush,
                HorizontalAlignment = HorizontalAlignment.Right,
                Child = new Border
                {
                    Width = 14,
                    Height = 14,
                    CornerRadius = new CornerRadius(7),
                    Background = ThemeManager.GroundBrush,
                    HorizontalAlignment = val ? HorizontalAlignment.Right : HorizontalAlignment.Left,
                    Margin = new Thickness(2)
                }
            };
            grid.Children.Add(pill);
            var wrap = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(8, 6, 8, 6), Background = Brushes.Transparent, Child = grid };
            wrap.MouseEnter += (_, __) => wrap.Background = ThemeManager.HoverBrush;
            wrap.MouseLeave += (_, __) => wrap.Background = Brushes.Transparent;
            wrap.MouseLeftButtonUp += (_, __) => { onChange(!val); RenderBody(); };
            _body.Children.Add(wrap);
        }

        private void AddEnumRow(string label, string[] options, int selected, Action<int> onChange)
        {
            var grid = new Grid { Margin = new Thickness(0, 4, 0, 4) };
            grid.Children.Add(new TextBlock { Text = label, FontFamily = UiKit.UiFont, FontSize = 12.5, Foreground = ThemeManager.InkBrush, VerticalAlignment = VerticalAlignment.Center });
            var combo = new ComboBox
            {
                ItemsSource = options,
                SelectedIndex = Math.Max(0, Math.Min(options.Length - 1, selected)),
                Width = 190,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            combo.SelectionChanged += (_, __) => { if (combo.SelectedIndex >= 0) onChange(combo.SelectedIndex); };
            grid.Children.Add(combo);
            _body.Children.Add(grid);
        }

        private void AddItemRow(string title, string sub, Action onOpen, Action onDelete)
        {
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var stack = new StackPanel { Orientation = Orientation.Vertical };
            stack.Children.Add(new TextBlock { Text = string.IsNullOrEmpty(title) ? sub : title, FontFamily = UiKit.UiFont, FontSize = 12.5, FontWeight = FontWeights.Medium, Foreground = ThemeManager.InkBrush, TextTrimming = TextTrimming.CharacterEllipsis });
            if (!string.IsNullOrEmpty(sub))
            {
                stack.Children.Add(new TextBlock { Text = sub, FontFamily = UiKit.UiFont, FontSize = 11, Foreground = ThemeManager.MutedBrush, TextTrimming = TextTrimming.CharacterEllipsis });
            }
            grid.Children.Add(stack);

            if (onDelete != null)
            {
                var del = UiKit.MakeIconButton(Icons.Trash, "Remove", onDelete, 24, 12);
                Grid.SetColumn(del, 1);
                grid.Children.Add(del);
            }

            var row = new Border
            {
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(10, 6, 10, 6),
                Margin = new Thickness(0, 0, 0, 2),
                Background = Brushes.Transparent,
                Cursor = onOpen != null ? Cursors.Hand : Cursors.Arrow,
                Child = grid
            };
            row.MouseEnter += (_, __) => row.Background = ThemeManager.HoverBrush;
            row.MouseLeave += (_, __) => row.Background = Brushes.Transparent;
            if (onOpen != null) row.MouseLeftButtonUp += (_, __) => onOpen();
            _body.Children.Add(row);
        }

        private void AddEmptyHint(string msg)
        {
            _body.Children.Add(new TextBlock { Text = msg, FontFamily = UiKit.UiFont, FontSize = 12.5, Foreground = ThemeManager.MutedBrush, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 6, 2, 6) });
        }

        private static string FormatBytes(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            if (bytes < 1024 * 1024) return (bytes / 1024.0).ToString("0.0") + " KB";
            return (bytes / (1024.0 * 1024.0)).ToString("0.0") + " MB";
        }
    }
}
