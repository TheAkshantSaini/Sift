using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Wpf;
using Sift.Core;
using Sift.Models;

namespace Sift.UI
{
    /// <summary>
    /// Primary Sift browser window: Sidebar / Top Strip layouts, Windows 11 Glass backdrop,
    /// Profiles & Spaces, Pin Folders & Live RSS Folders, Split View, What's Playing,
    /// Link Peek, Reader (HTML + Markdown twin), Site Styles, Translate, Page Capture,
    /// Windows Hello Vault, and Agent Control.
    /// </summary>
    public sealed class MainWindow : Window
    {
        private readonly BrowserManager _manager;
        private readonly WebPaneHost _host;
        private readonly AgentControlServer _agentServer;

        private readonly OmniboxOverlay _omnibox;
        private readonly SiteCardPopup _siteCard;
        private readonly FindBarOverlay _findBar;
        private readonly TabSwitcherOverlay _tabSwitcher;
        private readonly SidePanelsWindow _sidePanels;
        private readonly PeekOverlay _peekOverlay;
        private readonly WhatsPlayingPopup _whatsPlaying;

        private readonly Grid _rootGrid;
        private readonly Grid _mainBodyGrid;
        private readonly Border _topBar;
        private readonly Border _topTabsBar;
        private readonly Border _bookmarksBar;
        private readonly StackPanel _topLeftActions;
        private readonly StackPanel _topRightActions;
        private readonly Border _topAddressBorder;
        private readonly Border _topAddressChip;
        private readonly StackPanel _topAddressChipRow;
        private readonly TextBox _topAddressInput;
        private readonly TextBlock _topAddressPlaceholder;
        private readonly Border _sidebarHost;
        private readonly Border _sidebarGripHost;
        private readonly Border _sidebarGripPill;
        private readonly Border _stageOuter;
        private readonly Grid _stageGrid;
        private readonly Border _statusPill;
        private readonly TextBlock _statusPillText;
        private readonly Border _vaultBanner;
        private readonly StackPanel _vaultBannerContent;

        private readonly OmniboxFieldControl _newTabOmnibox;
        private readonly Border _newTabSurface;
        private Border _newTabLogoHost;
        private readonly DispatcherTimer _maintenanceTimer;

        private bool _isDraggingSidebar;
        private Point _sidebarDragStartScreen;
        private double _sidebarDragStartWidth;
        private string _draggingTabId;
        private Point _tabDragStartPoint;
        private TabModel _lastActiveTab;
        private double _sidebarScrollOffset;
        private string _renderedStageSignature = "";
        private string _lastBlankAnimatedTabId;
        private bool _suppressTopAddressSync;
        private readonly WindowChrome _windowChrome;
        private StackPanel _windowControlsPanel;

        public bool IsClosed { get; private set; }

        private string _pendingSaveHost;
        private string _pendingSaveUser;
        private string _pendingSavePass;
        private bool _pendingSaveIsHttp;

        public MainWindow(BrowserManager manager)
        {
            _manager = manager;
            Icon = UiKit.CreateAppIconSource();
            _host = new WebPaneHost(manager);
            _agentServer = new AgentControlServer(
                manager,
                url => Dispatcher.BeginInvoke(new Action(() =>
                {
                    var uri = AddressParser.TryParseAddress(url);
                    _manager.NewTab(uri != null ? uri.AbsoluteUri : url, false, true);
                })),
                id => Dispatcher.BeginInvoke(new Action(() => _manager.CloseTab(id))),
                async id =>
                {
                    var tcs = new TaskCompletionSource<string>();
                    _ = Dispatcher.BeginInvoke(new Action(async () =>
                    {
                        tcs.TrySetResult(await _host.ExtractPlainTextAsync(id));
                    }));
                    return await tcs.Task;
                });

            Title = "Sift";
            UseLayoutRounding = true;
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.Grayscale);
            MinWidth = 640;
            MinHeight = 460;
            double reqW = double.IsNaN(manager.Settings.WindowWidth) ? 1280 : Math.Max(640, manager.Settings.WindowWidth);
            double reqH = double.IsNaN(manager.Settings.WindowHeight) ? 820 : Math.Max(460, manager.Settings.WindowHeight);
            Width = reqW;
            Height = reqH;
            if (double.IsNaN(manager.Settings.SidebarWidth) || manager.Settings.SidebarWidth < Metrics.SidebarMin || manager.Settings.SidebarWidth > Metrics.SidebarMax)
                manager.Settings.SidebarWidth = Metrics.SidebarDefault;

            if (!double.IsNaN(manager.Settings.WindowLeft) && !double.IsNaN(manager.Settings.WindowTop))
            {
                double vLeft = SystemParameters.VirtualScreenLeft;
                double vTop = SystemParameters.VirtualScreenTop;
                double vRight = vLeft + SystemParameters.VirtualScreenWidth;
                double vBottom = vTop + SystemParameters.VirtualScreenHeight;
                double safeLeft = Math.Max(vLeft - reqW + 160, Math.Min(vRight - 160, manager.Settings.WindowLeft));
                double safeTop = Math.Max(vTop, Math.Min(vBottom - 120, manager.Settings.WindowTop));
                WindowStartupLocation = WindowStartupLocation.Manual;
                Left = safeLeft;
                Top = safeTop;
            }
            else
            {
                WindowStartupLocation = WindowStartupLocation.CenterScreen;
            }
            if (manager.Settings.WindowMaximized) WindowState = WindowState.Maximized;

            _windowChrome = new WindowChrome
            {
                CaptionHeight = 0,
                UseAeroCaptionButtons = false,
                ResizeBorderThickness = new Thickness(WindowState == WindowState.Maximized ? 0 : 6),
                GlassFrameThickness = new Thickness(-1),
                CornerRadius = new CornerRadius(0)
            };
            WindowChrome.SetWindowChrome(this, _windowChrome);

            _rootGrid = new Grid();
            var verticalDock = new DockPanel { LastChildFill = true };

            _topLeftActions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _topRightActions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _topAddressChipRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _topAddressChip = new Border
            {
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(7, 3, 7, 3),
                Margin = new Thickness(4, 0, 6, 0),
                Background = ThemeManager.GlassHoverBrush,
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
                Child = _topAddressChipRow
            };
            _topAddressChip.MouseLeftButtonUp += (_, e) => { e.Handled = true; HandleTopAddressChipClick(); };

            _topAddressInput = new TextBox
            {
                FontFamily = UiKit.UiFont,
                FontSize = 13,
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                VerticalContentAlignment = VerticalAlignment.Center,
                Foreground = ThemeManager.InkBrush,
                CaretBrush = ThemeManager.InkBrush
            };
            _topAddressPlaceholder = new TextBlock
            {
                FontFamily = UiKit.UiFont,
                FontSize = 13,
                Foreground = ThemeManager.MutedBrush,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            _topAddressBorder = BuildTopAddressBarShell();
            _topBar = BuildPermanentTopBar();
            DockPanel.SetDock(_topBar, Dock.Top);
            verticalDock.Children.Add(_topBar);

            _topTabsBar = new Border { Visibility = Visibility.Collapsed };
            DockPanel.SetDock(_topTabsBar, Dock.Top);
            verticalDock.Children.Add(_topTabsBar);

            _bookmarksBar = new Border { Visibility = Visibility.Collapsed };
            DockPanel.SetDock(_bookmarksBar, Dock.Top);
            verticalDock.Children.Add(_bookmarksBar);

            _mainBodyGrid = new Grid();
            _sidebarHost = new Border();
            _sidebarGripPill = new Border
            {
                Width = Metrics.GripWidth,
                Height = Metrics.GripRestHeight,
                CornerRadius = new CornerRadius(2),
                Background = ThemeManager.GlassBorderBrush,
                Opacity = 0.0,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            _sidebarGripHost = new Border
            {
                Width = 8,
                Background = Brushes.Transparent,
                Cursor = Cursors.SizeWE,
                Child = _sidebarGripPill
            };

            _stageGrid = new Grid();
            _stageOuter = new Border { Child = _stageGrid };

            _newTabOmnibox = new OmniboxFieldControl(_manager, _host);
            _newTabSurface = BuildNewTabSurface();

            _mainBodyGrid.Children.Add(_stageOuter);
            verticalDock.Children.Add(_mainBodyGrid);

            _rootGrid.Children.Add(verticalDock);

            _statusPillText = new TextBlock
            {
                FontFamily = UiKit.UiFont,
                FontSize = 11.5,
                Foreground = ThemeManager.InkBrush,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 420
            };
            _statusPill = new Border
            {
                Visibility = Visibility.Collapsed,
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(10, 5, 10, 5),
                Margin = new Thickness(16, 0, 0, 14),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Bottom,
                Background = ThemeManager.GlassCardBrush,
                BorderBrush = ThemeManager.GlassBorderBrush,
                BorderThickness = new Thickness(1),
                IsHitTestVisible = false,
                Child = _statusPillText
            };
            _rootGrid.Children.Add(_statusPill);

            _vaultBannerContent = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _vaultBanner = new Border
            {
                Visibility = Visibility.Collapsed,
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 16, 20, 0),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Background = ThemeManager.GlassCardBrush,
                BorderBrush = ThemeManager.GlassBorderBrush,
                BorderThickness = new Thickness(1),
                Child = _vaultBannerContent
            };
            _rootGrid.Children.Add(_vaultBanner);

            Content = _rootGrid;

            _omnibox = new OmniboxOverlay(this, _manager, _host);
            _siteCard = new SiteCardPopup(this, _manager);
            _findBar = new FindBarOverlay(this);
            _tabSwitcher = new TabSwitcherOverlay(this, _host);
            _sidePanels = new SidePanelsWindow(this, _manager, _host);
            _peekOverlay = new PeekOverlay(this, _manager.Settings);
            _whatsPlaying = new WhatsPlayingPopup(this, _manager, _host);

            WireEvents();
            SetupSidebarResize();

            _maintenanceTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
            _maintenanceTimer.Tick += async (_, __) =>
            {
                _manager.CheckIdleTabsForSleepAndClose();
                if (_manager.CurrentPinFolders.Any(f => !string.IsNullOrWhiteSpace(f.FeedUrl)))
                {
                    await _manager.RefreshLiveFoldersAsync();
                }
            };
            _maintenanceTimer.Start();

            Loaded += async (_, __) =>
            {
                ApplyMaximizeChromeInset();
                ThemeManager.ApplyDwmWindowChrome(this);
                WindowsAuth.ApplyGlassBackdrop(this, _manager.Settings.GlassWindow);
                _agentServer.SetEnabled(_manager.Settings.AllowCodingAgents);
                _lastActiveTab = _manager.ActiveTab;
                RefreshAll();
                await SyncStageViewsAsync();
                if (_manager.CurrentPinFolders.Any(f => !string.IsNullOrWhiteSpace(f.FeedUrl)))
                {
                    _ = _manager.RefreshLiveFoldersAsync();
                }
            };

            StateChanged += (_, __) =>
            {
                ApplyMaximizeChromeInset();
                // Rebuild window controls so the max/restore icon is correct
                if (_windowControlsPanel != null)
                {
                    var parent = _windowControlsPanel.Parent as StackPanel;
                    if (parent != null)
                    {
                        int idx = parent.Children.IndexOf(_windowControlsPanel);
                        parent.Children.RemoveAt(idx);
                        _windowControlsPanel = BuildWindowControls();
                        parent.Children.Insert(idx, _windowControlsPanel);
                    }
                }
                UpdateTopBar();
                UpdateAllWebClips();
            };

            Closing += (_, __) =>
            {
                IsClosed = true;
                try { _maintenanceTimer.Stop(); } catch { }
                try { _agentServer.Dispose(); } catch { }

                _manager.Settings.WindowMaximized = WindowState == WindowState.Maximized;
                if (WindowState == WindowState.Normal)
                {
                    _manager.Settings.WindowLeft = Left;
                    _manager.Settings.WindowTop = Top;
                    _manager.Settings.WindowWidth = Width;
                    _manager.Settings.WindowHeight = Height;
                }
                _manager.SaveAllSessions();

                try { _host.DisposeAll(); } catch { }
                CloseChildOverlays();
                try { Application.Current?.Shutdown(0); } catch { }
            };
        }

        private void ApplyMaximizeChromeInset()
        {
            bool max = WindowState == WindowState.Maximized;
            _rootGrid.Margin = max ? new Thickness(7) : new Thickness(0);
            if (_windowChrome != null)
                _windowChrome.ResizeBorderThickness = new Thickness(max ? 0 : 6);
        }

        private void CloseChildOverlays()
        {
            Window[] children = { _omnibox, _siteCard, _findBar, _tabSwitcher, _sidePanels, _peekOverlay, _whatsPlaying };
            foreach (var c in children)
            {
                try { c?.Close(); } catch { }
            }
            try
            {
                foreach (Window w in OwnedWindows.Cast<Window>().ToList())
                {
                    try { w.Close(); } catch { }
                }
            }
            catch { }
        }

        private Border BuildNewTabSurface()
        {
            _newTabOmnibox.Width = double.NaN;
            _newTabOmnibox.MaxWidth = Metrics.FieldWidth;
            _newTabOmnibox.HorizontalAlignment = HorizontalAlignment.Stretch;

            var stack = new StackPanel
            {
                Orientation = Orientation.Vertical,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Center,
                MaxWidth = Metrics.FieldWidth + 48,
                Margin = new Thickness(24, 0, 24, 60)
            };

            _newTabLogoHost = new Border
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 22),
                Child = UiKit.MakeSiftLogo(28, ThemeManager.FaintBrush)
            };
            stack.Children.Add(_newTabLogoHost);
            stack.Children.Add(_newTabOmnibox);

            return new Border { ClipToBounds = true, Child = stack };
        }

        private void WireEvents()
        {
            ThemeManager.ThemeChanged += () => Dispatcher.BeginInvoke(new Action(async () =>
            {
                _renderedStageSignature = "";
                ThemeManager.ApplyDwmWindowChrome(this);
                WindowsAuth.ApplyGlassBackdrop(this, _manager.Settings.GlassWindow);
                _host.ApplyThemeToAll();
                RefreshAll();
                await SyncStageViewsAsync();
            }));

            _manager.StateChanged += () => Dispatcher.BeginInvoke(new Action(async () =>
            {
                RefreshAll();
                await SyncStageViewsAsync();
                var visible = new HashSet<string>(_manager.VisibleStageTabs.Select(t => t.Id));
                _host.SetBackgroundMemoryMode(visible);
            }));

            _manager.ActiveTabChanged += tab => Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_lastActiveTab != null && _lastActiveTab.Id != tab?.Id)
                {
                    _host.AutoFloatPipIfPlaying(_lastActiveTab);
                }
                _lastActiveTab = tab;
                _vaultBanner.Visibility = Visibility.Collapsed;
                if (_findBar.IsVisible) _findBar.CloseBar();
            }));

            _manager.TabSuspendedRequested += tab => Dispatcher.BeginInvoke(new Action(() => _host.SuspendTab(tab)));
            _manager.TabDisposed += tab => Dispatcher.BeginInvoke(new Action(() => _host.DisposeTab(tab)));

            _agentServer.StatusChanged += () => Dispatcher.BeginInvoke(new Action(RenderChromeOnly));

            _host.TabStatusUpdated += tab => Dispatcher.BeginInvoke(new Action(() =>
            {
                if (tab.Id == _manager.ActiveTab?.Id)
                {
                    if (!string.IsNullOrWhiteSpace(tab.HoveredStatusUrl))
                    {
                        bool wasHidden = _statusPill.Visibility != Visibility.Visible;
                        _statusPillText.Text = tab.HoveredStatusUrl;
                        _statusPill.Visibility = Visibility.Visible;
                        if (wasHidden) Motion.SlideFadeIn(_statusPill, 0, 5, Motion.FastMs);
                    }
                    else
                    {
                        _statusPill.Visibility = Visibility.Collapsed;
                    }
                }
            }));

            _host.TabMetaUpdated += tab => Dispatcher.BeginInvoke(new Action(RenderChromeOnly));

            _host.OpenUrlInNewTabRequested += url => Dispatcher.BeginInvoke(new Action(() =>
            {
                _manager.NewTab(url, _manager.ActiveTab?.IsPrivate ?? false, activate: true, groupId: _manager.ActiveTab?.GroupId, nextToActive: true, openedFromLink: true);
            }));

            _host.OpenPopupWindowRequested += (url, w, h) => Dispatcher.BeginInvoke(new Action(() =>
            {
                OpenLittlePopupWindow(url, w, h);
            }));

            _host.PeekLinkRequested += url => Dispatcher.BeginInvoke(new Action(() =>
            {
                _peekOverlay.ShowPeek(url);
            }));

            _peekOverlay.OpenInTabRequested += url =>
            {
                _manager.NewTab(url, _manager.ActiveTab?.IsPrivate ?? false, activate: true, groupId: _manager.ActiveTab?.GroupId, nextToActive: true, openedFromLink: true);
            };

            _host.FindCountsUpdated += (idx, total) => Dispatcher.BeginInvoke(new Action(() => _findBar.UpdateCount(idx, total)));

            _host.CurtainElementPicked += (sel, lbl, note) => Dispatcher.BeginInvoke(new Action(async () =>
            {
                var tab = _manager.ActiveTab;
                if (tab == null) return;
                string host = CurtainHider.NormalizeHost(tab.Url);
                if (string.IsNullOrEmpty(host)) return;
                _manager.Curtain.Hide(host, new VeilRule { Selector = sel, Label = lbl, Note = note });
                if (_host.TryGetView(tab.Id, out var wv) && wv.CoreWebView2 != null)
                    await _host.RefreshDynamicPageScriptsAsync(wv.CoreWebView2, tab);
            }));

            _host.CurtainUndoRequested += () => Dispatcher.BeginInvoke(new Action(async () =>
            {
                var tab = _manager.ActiveTab;
                if (tab == null) return;
                string host = CurtainHider.NormalizeHost(tab.Url);
                if (_manager.Curtain.UndoLast(host) != null && _host.TryGetView(tab.Id, out var wv) && wv.CoreWebView2 != null)
                    await _host.RefreshDynamicPageScriptsAsync(wv.CoreWebView2, tab);
            }));

            _host.CurtainPickerClosed += () => Dispatcher.BeginInvoke(new Action(RenderChromeOnly));

            _host.PasswordSubmitDetected += (host, user, pass, isHttp) => Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_manager.ActiveTab?.IsPrivate == true) return;
                if (VaultStore.GetSecret(host, user) == pass) return;
                ShowSavePasswordPrompt(host, user, pass, isHttp);
            }));

            _host.PasswordInputFocused += (host, isHttp) => Dispatcher.BeginInvoke(new Action(() =>
            {
                var kept = VaultStore.KeptForHost(host, wide: true, allowHttpOnly: isHttp);
                if (kept.Count > 0) ShowAutofillPrompt(host, kept);
            }));

            _host.BrowserKeyIntercepted += HandleGlobalShortcut;
            PreviewKeyDown += (_, e) =>
            {
                if (HandleGlobalShortcut(e.Key == Key.System ? e.SystemKey : e.Key, Keyboard.Modifiers))
                    e.Handled = true;
            };
            PreviewKeyUp += (_, e) =>
            {
                if ((e.Key == Key.LeftCtrl || e.Key == Key.RightCtrl) && _tabSwitcher.IsVisible)
                    _tabSwitcher.Commit();
            };

            Action<string> onNavigate = url => { _omnibox.Hide(); NavigateActiveTab(url); };
            Action<string> onSwitch = tabId => { _omnibox.Hide(); _manager.SelectTab(tabId); };
            Action<string> onCmd = cmdId => { _omnibox.Hide(); ExecuteCommand(cmdId); };

            _omnibox.Field.NavigateRequested += onNavigate;
            _omnibox.Field.SwitchTabRequested += onSwitch;
            _omnibox.Field.CommandRequested += onCmd;
            _newTabOmnibox.NavigateRequested += onNavigate;
            _newTabOmnibox.SwitchTabRequested += onSwitch;
            _newTabOmnibox.CommandRequested += onCmd;

            _tabSwitcher.TabSelected += tabId => _manager.SelectTab(tabId);
            _findBar.QueryChanged += q => _ = _host.StartFindAsync(_manager.ActiveTab, q);
            _findBar.FindStepRequested += fwd => _host.FindNext(_manager.ActiveTab, fwd);
            _findBar.ClosedRequested += () => _host.StopFind(_manager.ActiveTab);
            _siteCard.ActionRequested += HandleSiteCardAction;

            _sidePanels.NavigateUrlRequested += url => NavigateActiveTab(url);
            _sidePanels.SettingsChanged += () =>
            {
                ThemeManager.ApplyDwmWindowChrome(this);
                WindowsAuth.ApplyGlassBackdrop(this, _manager.Settings.GlassWindow);
                _host.ApplyThemeToAll();
                RefreshAll();
                _ = SyncStageViewsAsync();
            };
            _sidePanels.HiddenElementsChanged += async () =>
            {
                var tab = _manager.ActiveTab;
                if (tab != null && _host.TryGetView(tab.Id, out var wv) && wv.CoreWebView2 != null)
                    await _host.RefreshDynamicPageScriptsAsync(wv.CoreWebView2, tab);
            };
            _sidePanels.SiteStylesChanged += async () =>
            {
                var tab = _manager.ActiveTab;
                if (tab != null && _host.TryGetView(tab.Id, out var wv) && wv.CoreWebView2 != null)
                    await _host.RefreshDynamicPageScriptsAsync(wv.CoreWebView2, tab);
            };
            _sidePanels.AgentControlToggled += on => _agentServer.SetEnabled(on);
            _sidePanels.ExtensionToggled += async (ext, on) =>
            {
                await _host.ApplyExtensionToggleAsync(_manager.ActiveTab, ext, on);
                RenderChromeOnly();
            };
            _sidePanels.ExtensionLaunchRequested += async ext =>
            {
                await _host.RunExtensionLauncherAsync(_manager.ActiveTab, ext);
            };
            _sidePanels.CreateProfileRequested += defName =>
            {
                string name = SimplePrompt("New Profile", "Profile name (separate sign-ins, history & bookmarks):", defName);
                if (!string.IsNullOrWhiteSpace(name)) _manager.CreateProfile(name);
            };

            SizeChanged += (_, __) => UpdateAllWebClips();
        }

        private void SetupSidebarResize()
        {
            _sidebarGripHost.MouseEnter += (_, __) =>
            {
                _sidebarGripPill.Opacity = 1.0;
                _sidebarGripPill.Height = Metrics.GripLitHeight;
                _sidebarGripPill.Background = ThemeManager.MutedBrush;
            };
            _sidebarGripHost.MouseLeave += (_, __) =>
            {
                if (!_isDraggingSidebar)
                {
                    _sidebarGripPill.Opacity = 0.0;
                    _sidebarGripPill.Height = Metrics.GripRestHeight;
                    _sidebarGripPill.Background = ThemeManager.FaintBrush;
                }
            };
            _sidebarGripHost.MouseLeftButtonDown += (_, e) =>
            {
                _isDraggingSidebar = true;
                _sidebarDragStartScreen = PointToScreen(e.GetPosition(this));
                _sidebarDragStartWidth = _manager.Settings.SidebarIconOnly ? Metrics.SidebarIconStripWidth : _manager.Settings.SidebarWidth;
                _sidebarGripHost.CaptureMouse();
                e.Handled = true;
            };
            _sidebarGripHost.MouseMove += (_, e) =>
            {
                if (!_isDraggingSidebar) return;
                Point now = PointToScreen(e.GetPosition(this));
                double dx = now.X - _sidebarDragStartScreen.X;
                if (_manager.Settings.SidebarSide == SidebarSide.Right) dx = -dx;

                double target = _sidebarDragStartWidth + dx;
                bool prevIconOnly = _manager.Settings.SidebarIconOnly;
                if (target < Metrics.SidebarNarrowThreshold)
                    _manager.Settings.SidebarIconOnly = true;
                else
                {
                    _manager.Settings.SidebarIconOnly = false;
                    _manager.Settings.SidebarWidth = Math.Max(Metrics.SidebarMin, Math.Min(Metrics.SidebarMax, target));
                }
                LayoutColumns();
                if (prevIconOnly != _manager.Settings.SidebarIconOnly) RenderChromeOnly();
                UpdateAllWebClips();
            };
            _sidebarGripHost.MouseLeftButtonUp += (_, __) =>
            {
                if (!_isDraggingSidebar) return;
                _isDraggingSidebar = false;
                _sidebarGripHost.ReleaseMouseCapture();
                _sidebarGripPill.Opacity = 0.0;
                _sidebarGripPill.Height = Metrics.GripRestHeight;
                _manager.SaveSettings();
            };
        }

        private Brush GetChromeFrameBrush(bool isFrameGround, int colorIndex)
        {
            var baseBrush = ThemeManager.GetChromeBrush(isFrameGround, colorIndex, _manager.Settings.GlassWindow);
            var active = _manager.ActiveTab;
            if (active != null &&
                !string.IsNullOrWhiteSpace(active.ThemeColor) &&
                ExtensionsHub.IsEnabled("adaptive-color", _manager.Settings) &&
                TryParseCssColor(active.ThemeColor, out Color adaptive) &&
                baseBrush is SolidColorBrush sb)
            {
                // Soft blend preserving glass readability & contrast
                double alpha = ThemeManager.IsDark ? 0.30 : 0.22;
                Color bc = sb.Color;
                byte r = (byte)Math.Round(bc.R * (1 - alpha) + adaptive.R * alpha);
                byte g = (byte)Math.Round(bc.G * (1 - alpha) + adaptive.G * alpha);
                byte b = (byte)Math.Round(bc.B * (1 - alpha) + adaptive.B * alpha);
                return ThemeManager.Frozen(Color.FromArgb(bc.A, r, g, b));
            }
            return baseBrush;
        }

        private static bool TryParseCssColor(string raw, out Color color)
        {
            color = default;
            if (string.IsNullOrWhiteSpace(raw)) return false;
            string s = raw.Trim();
            try
            {
                if (s.StartsWith("#"))
                {
                    if (s.Length == 4)
                    {
                        s = $"#{s[1]}{s[1]}{s[2]}{s[2]}{s[3]}{s[3]}";
                    }
                    object parsed = ColorConverter.ConvertFromString(s);
                    if (parsed is Color c) { color = c; return true; }
                }
                else if (s.StartsWith("rgb", StringComparison.OrdinalIgnoreCase))
                {
                    int open = s.IndexOf('(');
                    int close = s.LastIndexOf(')');
                    if (open >= 0 && close > open)
                    {
                        var parts = s.Substring(open + 1, close - open - 1).Split(',');
                        if (parts.Length >= 3 &&
                            byte.TryParse(parts[0].Trim(), out byte r) &&
                            byte.TryParse(parts[1].Trim(), out byte g) &&
                            byte.TryParse(parts[2].Trim(), out byte b))
                        {
                            color = Color.FromRgb(r, g, b);
                            return true;
                        }
                    }
                }
            }
            catch { }
            return false;
        }

        private void RefreshAll()
        {
            var s = _manager.Settings;
            var space = _manager.ActiveSpace;
            bool sidebarActive = s.SidebarMode && !s.SidebarFolded;

            var chromeBrush = GetChromeFrameBrush(true, space.ColorIndex);
            Background = s.GlassWindow ? Brushes.Transparent : chromeBrush;
            _rootGrid.Background = chromeBrush;
            _statusPill.Background = ThemeManager.GlassCardBrush;
            _statusPill.BorderBrush = ThemeManager.GlassBorderBrush;
            _vaultBanner.Background = ThemeManager.GlassCardBrush;
            _vaultBanner.BorderBrush = ThemeManager.GlassBorderBrush;

            _topBar.Visibility = Visibility.Visible;
            _topTabsBar.Visibility = !s.SidebarMode ? Visibility.Visible : Visibility.Collapsed;
            _bookmarksBar.Visibility = s.BookmarksBarVisible ? Visibility.Visible : Visibility.Collapsed;

            if (sidebarActive)
            {
                _stageOuter.Margin = new Thickness(
                    s.SidebarSide == SidebarSide.Left ? 0 : Metrics.CardGap,
                    Metrics.CardGap,
                    s.SidebarSide == SidebarSide.Right ? 0 : Metrics.CardGap,
                    Metrics.CardGap);
                _stageOuter.CornerRadius = new CornerRadius(Metrics.CardRadius);
                _stageOuter.BorderThickness = new Thickness(1);
                _stageOuter.BorderBrush = ThemeManager.GlassBorderBrush;
                _stageOuter.Background = ThemeManager.GroundBrush;
            }
            else
            {
                _stageOuter.Margin = new Thickness(0);
                _stageOuter.CornerRadius = new CornerRadius(0);
                _stageOuter.BorderThickness = new Thickness(0);
                _stageOuter.Background = ThemeManager.GroundBrush;
            }

            LayoutColumns();
            RenderChromeOnly();
        }

        private void LayoutColumns()
        {
            _mainBodyGrid.Children.Clear();
            _mainBodyGrid.ColumnDefinitions.Clear();

            var s = _manager.Settings;
            bool sidebarVisible = s.SidebarMode && !s.SidebarFolded;

            if (!sidebarVisible)
            {
                _mainBodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                Grid.SetColumn(_stageOuter, 0);
                _mainBodyGrid.Children.Add(_stageOuter);
                return;
            }

            double sbWidth = s.SidebarIconOnly ? Metrics.SidebarIconStripWidth : s.SidebarWidth;
            if (s.SidebarSide == SidebarSide.Left)
            {
                _mainBodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(sbWidth) });
                _mainBodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
                _mainBodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                Grid.SetColumn(_sidebarHost, 0);
                Grid.SetColumn(_sidebarGripHost, 1);
                Grid.SetColumn(_stageOuter, 2);
            }
            else
            {
                _mainBodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                _mainBodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
                _mainBodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(sbWidth) });
                Grid.SetColumn(_stageOuter, 0);
                Grid.SetColumn(_sidebarGripHost, 1);
                Grid.SetColumn(_sidebarHost, 2);
            }

            _mainBodyGrid.Children.Add(_sidebarHost);
            _mainBodyGrid.Children.Add(_sidebarGripHost);
            _mainBodyGrid.Children.Add(_stageOuter);
        }

        private Border BuildTopAddressBarShell()
        {
            var inputGrid = new Grid { VerticalAlignment = VerticalAlignment.Center };
            inputGrid.Children.Add(_topAddressPlaceholder);
            inputGrid.Children.Add(_topAddressInput);

            var row = new DockPanel { LastChildFill = true };
            DockPanel.SetDock(_topAddressChip, Dock.Left);
            row.Children.Add(_topAddressChip);
            row.Children.Add(inputGrid);

            var pill = new Border
            {
                Height = 32,
                MinWidth = 220,
                MaxWidth = 560,
                Margin = new Thickness(12, 0, 12, 0),
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(2, 0, 12, 0),
                Background = ThemeManager.GlassWashBrush,
                BorderBrush = ThemeManager.GlassBorderBrush,
                BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Center,
                Child = row
            };

            _topAddressInput.TextChanged += (_, __) =>
            {
                _topAddressPlaceholder.Visibility = string.IsNullOrEmpty(_topAddressInput.Text)
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            };
            _topAddressInput.GotKeyboardFocus += (_, __) =>
            {
                pill.BorderBrush = ThemeManager.AccentBrush;
                var tab = _manager.ActiveTab;
                if (tab != null && !tab.IsBlank && !_suppressTopAddressSync)
                {
                    _suppressTopAddressSync = true;
                    _topAddressInput.Text = tab.Url ?? "";
                    _suppressTopAddressSync = false;
                }
                Dispatcher.BeginInvoke(new Action(() => _topAddressInput.SelectAll()));
            };
            _topAddressInput.LostKeyboardFocus += (_, __) =>
            {
                pill.BorderBrush = ThemeManager.GlassBorderBrush;
                SyncTopAddressText();
            };
            _topAddressInput.PreviewKeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter)
                {
                    e.Handled = true;
                    string raw = _topAddressInput.Text?.Trim() ?? "";
                    if (raw.StartsWith(">"))
                    {
                        ShowOmnibox(false);
                        return;
                    }
                    string url = SearchEngines.ResolveNavigationUrl(raw, _manager.Settings);
                    if (!string.IsNullOrEmpty(url))
                    {
                        Keyboard.ClearFocus();
                        NavigateActiveTab(url);
                    }
                }
                else if (e.Key == Key.Escape)
                {
                    e.Handled = true;
                    Keyboard.ClearFocus();
                    SyncTopAddressText();
                }
            };
            pill.MouseEnter += (_, __) => { if (!_topAddressInput.IsKeyboardFocusWithin) pill.BorderBrush = ThemeManager.GlassSpecularBrush; };
            pill.MouseLeave += (_, __) => { if (!_topAddressInput.IsKeyboardFocusWithin) pill.BorderBrush = ThemeManager.GlassBorderBrush; };
            return pill;
        }

        private Border BuildPermanentTopBar()
        {
            var grid = new Grid { VerticalAlignment = VerticalAlignment.Center };
            AttachWindowDrag(grid);
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            grid.Children.Add(_topLeftActions);
            Grid.SetColumn(_topAddressBorder, 1);
            grid.Children.Add(_topAddressBorder);
            Grid.SetColumn(_topRightActions, 2);
            grid.Children.Add(_topRightActions);

            return new Border
            {
                Height = 44,
                Padding = new Thickness(10, 0, 8, 0),
                BorderThickness = new Thickness(0, 0, 0, 1),
                BorderBrush = ThemeManager.GlassBorderBrush,
                Background = GetChromeFrameBrush(true, _manager.ActiveSpace.ColorIndex),
                Child = grid
            };
        }

        private void RenderChromeOnly()
        {
            var activeTab = _manager.ActiveTab;
            Title = (activeTab == null || activeTab.IsBlank) ? "Sift" : activeTab.DisplayTitle + " — Sift";

            UpdateTopBar();
            if (_manager.Settings.SidebarMode)
            {
                if (!_manager.Settings.SidebarFolded) RenderSidebar();
            }
            else
            {
                RenderTopTabsBar();
            }

            if (_manager.Settings.BookmarksBarVisible) RenderBookmarksBar();
        }

        private void UpdateTopBar()
        {
            var s = _manager.Settings;
            var active = _manager.ActiveTab;
            bool sidebarVisible = s.SidebarMode && !s.SidebarFolded;

            _topBar.BorderBrush = ThemeManager.GlassBorderBrush;
            _topBar.Background = GetChromeFrameBrush(true, _manager.ActiveSpace.ColorIndex);

            _topLeftActions.Children.Clear();
            var sbBtn = UiKit.MakeIconButton(Icons.Sidebar,
                sidebarVisible ? "Hide Sidebar (Ctrl+S)" : "Show Sidebar (Ctrl+S)",
                SummonOrToggleSidebar, 30, 14,
                sidebarVisible ? ThemeManager.InkBrush : ThemeManager.MutedBrush);
            if (sidebarVisible) sbBtn.Background = ThemeManager.GlassHoverBrush;
            _topLeftActions.Children.Add(sbBtn);

            _topLeftActions.Children.Add(UiKit.MakeIconButton(Icons.Home, "Home / New Tab", GoHome, 30, 14));

            var backBtn = UiKit.MakeIconButton(Icons.Back, "Back (Alt+Left · Right-click for history)", GoBack, 30, 14,
                (active?.CanGoBack == true || (s.SwipeBackClosesTab && active?.OpenedFromLink == true)) ? ThemeManager.InkBrush : ThemeManager.FaintBrush);
            AttachBackHistoryMenu(backBtn, active);
            _topLeftActions.Children.Add(backBtn);

            _topLeftActions.Children.Add(UiKit.MakeIconButton(Icons.Forward, "Forward (Alt+Right)", GoForward, 30, 14,
                active?.CanGoForward == true ? ThemeManager.InkBrush : ThemeManager.FaintBrush));
            _topLeftActions.Children.Add(UiKit.MakeIconButton(active?.IsLoading == true ? Icons.Stop : Icons.Reload,
                active?.IsLoading == true ? "Stop loading" : "Reload (Ctrl+R)", () => ReloadOrStop(), 30, 14));

            UpdateTopAddressChipAndText();

            _topRightActions.Children.Clear();
            if (_manager.GetMediaTabs().Any())
                _topRightActions.Children.Add(UiKit.MakeIconButton(Icons.Volume, "What's playing", OpenWhatsPlaying, 30, 14, ThemeManager.AccentBrush));
            _topRightActions.Children.Add(UiKit.MakeIconButton(Icons.Split, "Split View (Ctrl+Alt+N)", () => _manager.SplitCurrentTab(), 30, 14));

            Border extBtn = null;
            int activeExtCount = ExtensionsHub.CountEnabled(_manager.Settings);
            extBtn = UiKit.MakeIconButton(Icons.Puzzle,
                activeExtCount > 0 ? $"Extensions ({activeExtCount} active)" : "Extensions & Page Tools",
                () => OpenExtensionsMenu(extBtn), 30, 14,
                activeExtCount > 0 ? ThemeManager.AccentBrush : null);
            _topRightActions.Children.Add(extBtn);

            var profBadge = new Border
            {
                Width = 22,
                Height = 22,
                CornerRadius = new CornerRadius(11),
                Background = ThemeManager.InkBrush,
                Margin = new Thickness(4, 0, 4, 0),
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = $"Profile: {_manager.ActiveProfile.Name} (click to switch)",
                Child = new TextBlock
                {
                    Text = _manager.ActiveProfile.Badge,
                    FontFamily = UiKit.UiFont,
                    FontSize = 11,
                    FontWeight = FontWeights.Bold,
                    Foreground = ThemeManager.GroundBrush,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            profBadge.MouseLeftButtonUp += (_, e) => { e.Handled = true; OpenProfileMenu(profBadge); };
            _topRightActions.Children.Add(profBadge);

            Border menuBtn = null;
            menuBtn = UiKit.MakeIconButton(Icons.Menu, "Menu & Settings", () => OpenHamburgerMenu(menuBtn), 30, 14);
            _topRightActions.Children.Add(menuBtn);

            _topRightActions.Children.Add(new Border
            {
                Width = 1,
                Height = 14,
                Background = ThemeManager.GlassBorderBrush,
                Margin = new Thickness(6, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            _windowControlsPanel = BuildWindowControls();
            _topRightActions.Children.Add(_windowControlsPanel);
        }

        private void UpdateTopAddressChipAndText()
        {
            var active = _manager.ActiveTab;
            _topAddressChip.Background = ThemeManager.GlassHoverBrush;
            _topAddressChipRow.Children.Clear();

            if (active == null || active.IsBlank)
            {
                string engineName = SearchEngines.GetTitle(_manager.Settings.SearchEngine);
                string badgeLetter = engineName.Length > 0 ? engineName.Substring(0, 1).ToUpperInvariant() : "S";
                var circle = new Border
                {
                    Width = 18,
                    Height = 18,
                    CornerRadius = new CornerRadius(9),
                    Background = ThemeManager.AccentBrush,
                    Margin = new Thickness(0, 0, 4, 0),
                    Child = new TextBlock
                    {
                        Text = badgeLetter,
                        FontFamily = UiKit.UiFont,
                        FontSize = 10.5,
                        FontWeight = FontWeights.Bold,
                        Foreground = Brushes.White,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                };
                _topAddressChipRow.Children.Add(circle);
                _topAddressChipRow.Children.Add(UiKit.MakeIcon(Icons.ChevronDown, 9, ThemeManager.MutedBrush, 1.8));
                _topAddressChip.ToolTip = $"Search engine: {engineName} (click to switch)";
                _topAddressPlaceholder.Text = $"Search with {engineName} or enter address";
            }
            else
            {
                var atRest = AddressParser.GetAtRest(active.Url);
                string iconPath = atRest.Kind == SiteSecurityKind.NotSecure ? Icons.Unlock : Icons.Lock;
                Brush iconBrush = atRest.Kind == SiteSecurityKind.Secure ? ThemeManager.SafeBrush
                    : (atRest.Kind == SiteSecurityKind.NotSecure ? ThemeManager.UnsafeBrush : ThemeManager.MutedBrush);
                _topAddressChipRow.Children.Add(UiKit.MakeIcon(iconPath, 12, iconBrush));
                _topAddressChipRow.Children.Add(new Border { Width = 3 });
                _topAddressChipRow.Children.Add(UiKit.MakeIcon(Icons.ChevronDown, 9, ThemeManager.MutedBrush, 1.8));
                _topAddressChip.ToolTip = "Site security, Shield, zoom & tools";
                _topAddressPlaceholder.Text = "Search or enter address";
            }

            SyncTopAddressText();
        }

        private void SyncTopAddressText()
        {
            if (_topAddressInput.IsKeyboardFocusWithin) return;
            var active = _manager.ActiveTab;
            _suppressTopAddressSync = true;
            _topAddressInput.Text = (active == null || active.IsBlank) ? "" : AddressParser.Editable(active.Url);
            _suppressTopAddressSync = false;
            _topAddressPlaceholder.Visibility = string.IsNullOrEmpty(_topAddressInput.Text) ? Visibility.Visible : Visibility.Collapsed;
            _topAddressInput.Foreground = ThemeManager.InkBrush;
            _topAddressInput.CaretBrush = ThemeManager.InkBrush;
            _topAddressPlaceholder.Foreground = ThemeManager.MutedBrush;
            _topAddressBorder.Background = ThemeManager.GlassWashBrush;
            _topAddressBorder.BorderBrush = ThemeManager.GlassBorderBrush;
        }

        private void HandleTopAddressChipClick()
        {
            var active = _manager.ActiveTab;
            if (active != null && !active.IsBlank)
            {
                OpenSiteCardFromHeader();
                return;
            }
            var cm = new ContextMenu();
            foreach (SearchEngineKind kind in Enum.GetValues(typeof(SearchEngineKind)))
            {
                var k = kind;
                string mark = _manager.Settings.SearchEngine == k ? "✓ " : "";
                AddMenuItem(cm, mark + SearchEngines.GetTitle(k), () =>
                {
                    _manager.Settings.SearchEngine = k;
                    _manager.SaveSettings();
                    UpdateTopAddressChipAndText();
                });
            }
            cm.PlacementTarget = _topAddressChip;
            cm.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            cm.IsOpen = true;
        }

        private void OpenProfileMenu(FrameworkElement anchor)
        {
            var cm = new ContextMenu();
            foreach (var p in _manager.Profiles)
            {
                var prof = p;
                string mark = prof.Id == _manager.ActiveProfile.Id ? "✓ " : "";
                AddMenuItem(cm, $"{mark}{prof.Badge} · {prof.Name}", () => _manager.SwitchProfile(prof.Id));
            }
            cm.Items.Add(new Separator());
            AddMenuItem(cm, "New Profile...", () =>
            {
                string name = SimplePrompt("New Profile", "Profile name (separate sign-ins, history & bookmarks):", "Work");
                if (!string.IsNullOrWhiteSpace(name)) _manager.CreateProfile(name);
            });
            AddMenuItem(cm, "Profile & Sync Settings...", () => OpenPanel(PanelKind.Settings));
            cm.PlacementTarget = anchor;
            cm.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            cm.IsOpen = true;
        }

        private void OpenExtensionsMenu(FrameworkElement anchor)
        {
            var cm = new ContextMenu();
            int activeCount = ExtensionsHub.CountEnabled(_manager.Settings);
            string hubLabel = activeCount > 0
                ? $"Extensions Hub ({activeCount} active)..."
                : "Extensions Hub (9 Built-in Tools)...";
            AddMenuItem(cm, hubLabel, () => OpenPanel(PanelKind.Extensions));
            cm.Items.Add(new Separator());
            foreach (var ext in ExtensionsHub.All)
            {
                var captured = ext;
                bool on = ExtensionsHub.IsEnabled(captured.Id, _manager.Settings);
                string prefix = on ? "✓ " : "    ";
                AddMenuItem(cm, $"{prefix}{captured.Icon} {captured.Name}", async () =>
                {
                    bool next = !ExtensionsHub.IsEnabled(captured.Id, _manager.Settings);
                    ExtensionsHub.SetEnabled(captured.Id, next, _manager.Settings);
                    _manager.SaveSettings();
                    await _host.ApplyExtensionToggleAsync(_manager.ActiveTab, captured, next);
                    RenderChromeOnly();
                });
            }
            cm.Items.Add(new Separator());
            AddMenuItem(cm, "Reading Mode (Ctrl+Shift+R)", ToggleReaderMode);
            AddMenuItem(cm, "Hide Elements on Page (Ctrl+Shift+H)", StartElementPicker);
            AddMenuItem(cm, "Edit Site CSS Style...", () => OpenPanel(PanelKind.SiteStyle));
            AddMenuItem(cm, "Darken This Site (Ctrl+Shift+D)", ToggleDuskCurrentSite);
            AddMenuItem(cm, "Translate Page", () => _ = _host.TranslateTabAsync(_manager.ActiveTab));
            AddMenuItem(cm, "Float Video (PiP · Ctrl+Shift+P)", TriggerPip);
            AddMenuItem(cm, "Capture Page PNG", CaptureCurrentPage);
            AddMenuItem(cm, "Web Inspector (DevTools · F12)", OpenDevTools);
            cm.Items.Add(new Separator());
            AddMenuItem(cm, "Manage Unpacked Chrome Extensions...", () => OpenPanel(PanelKind.Settings));
            cm.PlacementTarget = anchor;
            cm.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            cm.IsOpen = true;
        }

        private void OpenHamburgerMenu(FrameworkElement anchor)
        {
            var cm = new ContextMenu();
            AddMenuItem(cm, "New Tab (Ctrl+T)", () => _manager.NewTab("", false, true));
            AddMenuItem(cm, "New Private Tab (Ctrl+Shift+N)", () => _manager.NewTab("", true, true));
            AddMenuItem(cm, "Open Command Palette (Ctrl+L)", () => ShowOmnibox(false));
            cm.Items.Add(new Separator());
            AddMenuItem(cm, _manager.Settings.SidebarMode && !_manager.Settings.SidebarFolded ? "Hide Sidebar (Ctrl+S)" : "Summon Sidebar (Ctrl+S)", SummonOrToggleSidebar);
            AddMenuItem(cm, _manager.Settings.SidebarMode ? "Switch to Top Tab Bar (Ctrl+Shift+S)" : "Switch to Vertical Sidebar (Ctrl+Shift+S)", ToggleSidebarMode);
            cm.Items.Add(new Separator());
            AddMenuItem(cm, "Bookmarks", () => OpenPanel(PanelKind.Bookmarks));
            AddMenuItem(cm, "History (Ctrl+H)", () => OpenPanel(PanelKind.History));
            AddMenuItem(cm, "Downloads (Ctrl+J)", () => OpenPanel(PanelKind.Downloads));
            AddMenuItem(cm, "Passwords Vault (Ctrl+Alt+L)", () => OpenPanel(PanelKind.Passwords));
            AddMenuItem(cm, "Archived Tabs", () => OpenPanel(PanelKind.Archived));
            AddMenuItem(cm, "Bring Things Over (Import)...", () => OpenPanel(PanelKind.Import));
            cm.Items.Add(new Separator());
            AddMenuItem(cm, "Settings (Ctrl+,)", () => OpenPanel(PanelKind.Settings));
            cm.PlacementTarget = anchor;
            cm.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            cm.IsOpen = true;
        }

        private void GoHome()
        {
            var tab = _manager.ActiveTab;
            if (tab != null && tab.IsPinned && !string.IsNullOrEmpty(tab.PinHomeUrl))
            {
                _ = NavigateTab(tab, tab.PinHomeUrl);
                return;
            }
            var existingBlank = _manager.CurrentTabs.FirstOrDefault(t => t.IsBlank);
            if (existingBlank != null) _manager.SelectTab(existingBlank.Id);
            else _manager.NewTab("", false, true);
        }

        private void SummonOrToggleSidebar()
        {
            if (!_manager.Settings.SidebarMode)
            {
                _manager.Settings.SidebarMode = true;
                _manager.Settings.SidebarFolded = false;
                _manager.SaveSettings();
                RefreshAll();
                Motion.SlideFadeIn(_sidebarHost, _manager.Settings.SidebarSide == SidebarSide.Left ? -18 : 18, 0, Motion.StandardMs);
                UpdateAllWebClips();
                return;
            }
            ToggleSidebarFold();
        }

        private void RenderSidebar()
        {
            var s = _manager.Settings;
            bool iconOnly = s.SidebarIconOnly;

            var dock = new DockPanel { LastChildFill = true };
            _sidebarHost.Padding = new Thickness(10, 8, 6, 10);
            _sidebarHost.Background = Brushes.Transparent;

            var topArea = new StackPanel { Orientation = Orientation.Vertical };

            // Pinned tabs (loose squares + pinned folders + live RSS folders)
            var loosePins = _manager.CurrentTabs.Where(t => t.IsPinned && string.IsNullOrEmpty(t.PinFolderId)).ToList();
            if (loosePins.Count > 0)
            {
                var pinWrap = new WrapPanel { Margin = new Thickness(0, 6, 0, 4) };
                foreach (var p in loosePins) pinWrap.Children.Add(BuildPinnedSquare(p));
                topArea.Children.Add(pinWrap);
            }

            if (!iconOnly)
            {
                foreach (var pf in _manager.CurrentPinFolders)
                {
                    topArea.Children.Add(BuildPinFolderBlock(pf));
                }
            }

            DockPanel.SetDock(topArea, Dock.Top);
            dock.Children.Add(topArea);

            var footer = new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(0, 6, 0, 0) };
            if (!iconOnly && _agentServer.IsRunning)
            {
                var agentPill = UiKit.MakePillButton("Agent connected · Stop", () =>
                {
                    _manager.Settings.AllowCodingAgents = false;
                    _manager.SaveSettings();
                    _agentServer.Stop();
                }, false, 24);
                agentPill.Margin = new Thickness(0, 0, 0, 6);
                footer.Children.Add(agentPill);
            }
            if (s.SpacesEnabled) footer.Children.Add(BuildSpacesStrip(iconOnly));
            footer.Children.Add(BuildSidebarFooterActions(iconOnly));
            DockPanel.SetDock(footer, Dock.Bottom);
            dock.Children.Add(footer);

            var tabStack = new StackPanel { Orientation = Orientation.Vertical };
            var loose = _manager.CurrentTabs.Where(t => !t.IsPinned).ToList();

            if (s.TabGroupsEnabled && !iconOnly)
            {
                foreach (var grp in _manager.CurrentGroups)
                {
                    var members = loose.Where(t => t.GroupId == grp.Id).ToList();
                    tabStack.Children.Add(BuildGroupHeader(grp, members.Count));
                    if (!grp.IsCollapsed)
                    {
                        foreach (var t in members) tabStack.Children.Add(BuildSidebarTabRow(t, false));
                    }
                }
                foreach (var t in loose.Where(t => string.IsNullOrEmpty(t.GroupId) || !_manager.CurrentGroups.Any(g => g.Id == t.GroupId)))
                    tabStack.Children.Add(BuildSidebarTabRow(t, false));
            }
            else
            {
                foreach (var t in loose) tabStack.Children.Add(BuildSidebarTabRow(t, iconOnly));
            }

            if (!iconOnly)
            {
                var newTabRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                newTabRow.Children.Add(UiKit.MakeIcon(Icons.Plus, 12, ThemeManager.MutedBrush));
                newTabRow.Children.Add(new TextBlock
                {
                    Text = "New Tab",
                    FontFamily = UiKit.UiFont,
                    FontSize = 12.5,
                    Foreground = ThemeManager.MutedBrush,
                    Margin = new Thickness(8, 0, 0, 0)
                });
                var ntBorder = new Border
                {
                    Height = 30,
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(10, 0, 10, 0),
                    Margin = new Thickness(0, 4, 0, 0),
                    Background = Brushes.Transparent,
                    Cursor = Cursors.Hand,
                    Child = newTabRow
                };
                ntBorder.MouseEnter += (_, __) => ntBorder.Background = ThemeManager.HoverBrush;
                ntBorder.MouseLeave += (_, __) => ntBorder.Background = Brushes.Transparent;
                ntBorder.MouseLeftButtonUp += (_, __) => _manager.NewTab("", false, true);
                tabStack.Children.Add(ntBorder);

                if (_manager.SleepingTabCount > 0)
                {
                    tabStack.Children.Add(new TextBlock
                    {
                        Text = $"{_manager.SleepingTabCount} tab{(_manager.SleepingTabCount == 1 ? "" : "s")} asleep",
                        FontFamily = UiKit.UiFont,
                        FontSize = 10.5,
                        Foreground = ThemeManager.FaintBrush,
                        Margin = new Thickness(10, 6, 0, 0)
                    });
                }
            }

            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = tabStack
            };
            scroll.ScrollChanged += (_, __) => _sidebarScrollOffset = scroll.VerticalOffset;
            if (_sidebarScrollOffset > 0)
            {
                Dispatcher.BeginInvoke(new Action(() => scroll.ScrollToVerticalOffset(_sidebarScrollOffset)), DispatcherPriority.Loaded);
            }
            dock.Children.Add(scroll);
            _sidebarHost.Child = dock;
        }

        private void AttachBackHistoryMenu(Border backBtn, TabModel tab)
        {
            if (tab == null || tab.NavHistory.Count <= 1) return;
            var cm = new ContextMenu();
            for (int i = tab.NavHistory.Count - 2; i >= 0; i--)
            {
                int steps = (tab.NavHistory.Count - 1) - i;
                var entry = tab.NavHistory[i];
                var item = new MenuItem { Header = string.IsNullOrWhiteSpace(entry.Title) ? entry.Url : entry.Title };
                item.Click += (_, __) =>
                {
                    if (_host.TryGetView(tab.Id, out var wv) && wv.CoreWebView2 != null)
                    {
                        for (int s = 0; s < steps && wv.CoreWebView2.CanGoBack; s++) wv.CoreWebView2.GoBack();
                    }
                };
                cm.Items.Add(item);
            }
            backBtn.ContextMenu = cm;
        }

        private UIElement BuildPinFolderBlock(PinFolderModel pf)
        {
            var block = new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(0, 2, 0, 2) };
            bool isLive = !string.IsNullOrWhiteSpace(pf.FeedUrl);
            int unreadFeed = isLive ? (pf.FeedItems?.Count(i => i.IsUnread) ?? 0) : 0;

            var hdr = new Grid { Cursor = Cursors.Hand };
            var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            left.Children.Add(UiKit.MakeIcon(pf.IsCollapsed ? Icons.ChevronRight : Icons.ChevronDown, 10, ThemeManager.MutedBrush));
            left.Children.Add(new TextBlock
            {
                Text = pf.Title + (unreadFeed > 0 ? $" · {unreadFeed}" : ""),
                FontFamily = UiKit.UiFont,
                FontSize = 11.5,
                FontWeight = FontWeights.Medium,
                Foreground = ThemeManager.MutedBrush,
                Margin = new Thickness(6, 0, 0, 0)
            });
            hdr.Children.Add(left);

            var hdrWrap = new Border
            {
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(8, 4, 8, 4),
                Background = Brushes.Transparent,
                Child = hdr
            };
            hdrWrap.MouseEnter += (_, __) => hdrWrap.Background = ThemeManager.HoverBrush;
            hdrWrap.MouseLeave += (_, __) => hdrWrap.Background = Brushes.Transparent;
            hdrWrap.MouseLeftButtonUp += (_, __) => _manager.TogglePinFolderCollapsed(pf.Id);
            var cm = new ContextMenu();
            if (isLive) AddMenuItem(cm, "Refresh Live Feed", () => _ = _manager.RefreshLiveFoldersAsync());
            AddMenuItem(cm, "Delete Folder", () => _manager.DeletePinFolder(pf.Id));
            hdrWrap.ContextMenu = cm;
            block.Children.Add(hdrWrap);

            if (!pf.IsCollapsed)
            {
                foreach (var p in _manager.CurrentTabs.Where(t => t.IsPinned && t.PinFolderId == pf.Id))
                {
                    block.Children.Add(BuildSidebarTabRow(p, false));
                }
                if (isLive && pf.FeedItems != null)
                {
                    foreach (var fi in pf.FeedItems.Take(6))
                    {
                        var row = new Border
                        {
                            CornerRadius = new CornerRadius(7),
                            Padding = new Thickness(18, 4, 8, 4),
                            Background = Brushes.Transparent,
                            Cursor = Cursors.Hand,
                            Child = new TextBlock
                            {
                                Text = (fi.IsUnread ? "• " : "") + fi.Title,
                                FontFamily = UiKit.UiFont,
                                FontSize = 11.5,
                                FontWeight = fi.IsUnread ? FontWeights.Medium : FontWeights.Normal,
                                Foreground = fi.IsUnread ? ThemeManager.InkBrush : ThemeManager.MutedBrush,
                                TextTrimming = TextTrimming.CharacterEllipsis
                            }
                        };
                        row.MouseEnter += (_, __) => row.Background = ThemeManager.HoverBrush;
                        row.MouseLeave += (_, __) => row.Background = Brushes.Transparent;
                        row.MouseLeftButtonUp += (_, __) =>
                        {
                            fi.IsUnread = false;
                            _manager.SaveSession();
                            _manager.NewTab(fi.Url, false, true);
                        };
                        block.Children.Add(row);
                    }
                }
            }
            return block;
        }

        private Border BuildPinnedSquare(TabModel tab)
        {
            bool isLive = _manager.ActiveTab?.Id == tab.Id || _manager.VisibleStageTabs.Any(t => t.Id == tab.Id);
            var grid = new Grid();
            var mark = UiKit.MakeTabMark(tab, 16, _host.FaviconCache, _manager.Settings.ShowLettersInsteadOfIcons);
            mark.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
            mark.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            grid.Children.Add(mark);

            int unread = _manager.Settings.CountsOnPins ? tab.UnreadCount : 0;
            if (unread > 0)
            {
                var badge = new Border
                {
                    MinWidth = 14,
                    Height = 14,
                    CornerRadius = new CornerRadius(7),
                    Padding = new Thickness(3, 0, 3, 0),
                    Background = ThemeManager.AccentBrush,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(0, -3, -3, 0),
                    Child = new TextBlock
                    {
                        Text = unread > 99 ? "99+" : unread.ToString(),
                        FontFamily = UiKit.UiFont,
                        FontSize = 9,
                        FontWeight = FontWeights.Bold,
                        Foreground = Brushes.White,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                };
                grid.Children.Add(badge);
            }
            else if (tab.IsPlayingAudio || tab.IsMuted)
            {
                var vol = UiKit.MakeIcon(tab.IsMuted ? Icons.VolumeMute : Icons.Volume, 9, ThemeManager.InkBrush, 1.8);
                vol.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Right);
                vol.SetValue(VerticalAlignmentProperty, VerticalAlignment.Bottom);
                vol.SetValue(MarginProperty, new Thickness(0, 0, 3, 3));
                grid.Children.Add(vol);
            }

            var tile = new Border
            {
                Width = Metrics.PinSize,
                Height = Metrics.PinSize,
                CornerRadius = new CornerRadius(9),
                Margin = new Thickness(0, 0, 4, 4),
                Background = isLive ? ThemeManager.GlassWashBrush : ThemeManager.TileBrush,
                BorderThickness = new Thickness(1),
                BorderBrush = isLive ? ThemeManager.GlassBorderBrush : Brushes.Transparent,
                Cursor = Cursors.Hand,
                ToolTip = tab.DisplayTitle + "\n(Double-click to return to pinned home)",
                Child = grid
            };
            tile.MouseEnter += (_, __) => { if (!isLive) { tile.Background = ThemeManager.GlassHoverBrush; tile.BorderBrush = ThemeManager.GlassBorderBrush; } };
            tile.MouseLeave += (_, __) => { if (!isLive) { tile.Background = ThemeManager.TileBrush; tile.BorderBrush = Brushes.Transparent; } };
            tile.MouseLeftButtonUp += (_, e) =>
            {
                if (e.ClickCount >= 2 && !string.IsNullOrEmpty(tab.PinHomeUrl))
                {
                    _manager.SelectTab(tab.Id);
                    _ = NavigateTab(tab, tab.PinHomeUrl);
                }
                else
                {
                    _manager.SelectTab(tab.Id);
                }
            };
            tile.ContextMenu = BuildTabContextMenu(tab);
            return tile;
        }

        private UIElement BuildGroupHeader(TabGroupModel grp, int count)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(UiKit.MakeIcon(grp.IsCollapsed ? Icons.ChevronRight : Icons.ChevronDown, 11, ThemeManager.MutedBrush));
            row.Children.Add(new TextBlock
            {
                Text = $"{grp.Title} ({count})",
                FontFamily = UiKit.UiFont,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = ThemeManager.MutedBrush,
                Margin = new Thickness(6, 0, 0, 0)
            });

            var b = new Border
            {
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(8, 5, 8, 5),
                Margin = new Thickness(0, 4, 0, 2),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                Child = row
            };
            b.MouseEnter += (_, __) => b.Background = ThemeManager.HoverBrush;
            b.MouseLeave += (_, __) => b.Background = Brushes.Transparent;
            b.MouseLeftButtonUp += (_, __) => _manager.ToggleGroupCollapsed(grp.Id);
            return b;
        }

        private Border BuildSidebarTabRow(TabModel tab, bool iconOnly)
        {
            bool isLive = _manager.VisibleStageTabs.Any(t => t.Id == tab.Id);
            bool isFocused = _manager.ActiveTab?.Id == tab.Id;

            if (iconOnly)
            {
                var markOnly = UiKit.MakeTabMark(tab, 16, _host.FaviconCache, _manager.Settings.ShowLettersInsteadOfIcons);
                var sq = new Border
                {
                    Width = 36,
                    Height = 34,
                    CornerRadius = new CornerRadius(8),
                    Margin = new Thickness(0, 1, 0, 1),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Background = isFocused ? ThemeManager.WashBrush : Brushes.Transparent,
                    Opacity = tab.IsSleeping ? 0.55 : 1.0,
                    Cursor = Cursors.Hand,
                    ToolTip = tab.DisplayTitle,
                    Child = markOnly
                };
                sq.MouseLeftButtonUp += (_, __) => _manager.SelectTab(tab.Id);
                sq.ContextMenu = BuildTabContextMenu(tab);
                return sq;
            }

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var mark = UiKit.MakeTabMark(tab, 15, _host.FaviconCache, _manager.Settings.ShowLettersInsteadOfIcons);
            mark.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Left);
            mark.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            grid.Children.Add(mark);

            var titleStack = new StackPanel { Orientation = Orientation.Vertical, VerticalAlignment = VerticalAlignment.Center };
            titleStack.Children.Add(new TextBlock
            {
                Text = tab.DisplayTitle,
                FontFamily = UiKit.UiFont,
                FontSize = 12.5,
                FontWeight = isFocused ? FontWeights.Medium : FontWeights.Normal,
                Foreground = isFocused ? ThemeManager.InkBrush : ThemeManager.MutedBrush,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            if (isFocused && _manager.Settings.ShowAddressOnTab && !tab.IsBlank)
            {
                var atRest = AddressParser.GetAtRest(tab.Url);
                if (!string.IsNullOrEmpty(atRest.Name))
                {
                    titleStack.Children.Add(new TextBlock
                    {
                        Text = atRest.FullText,
                        FontFamily = UiKit.UiFont,
                        FontSize = 10.5,
                        Foreground = atRest.Kind == SiteSecurityKind.NotSecure ? ThemeManager.UnsafeBrush : ThemeManager.MutedBrush,
                        TextTrimming = TextTrimming.CharacterEllipsis
                    });
                }
            }
            Grid.SetColumn(titleStack, 1);
            grid.Children.Add(titleStack);

            var rightBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (tab.IsPlayingAudio || tab.IsMuted)
            {
                rightBtns.Children.Add(UiKit.MakeIconButton(tab.IsMuted ? Icons.VolumeMute : Icons.Volume,
                    tab.IsMuted ? "Unmute" : "Mute", () => ToggleMuteTab(tab), 20, 11));
            }
            var closeBtn = UiKit.MakeIconButton(Icons.Close, "Close tab (Ctrl+W)", () => _manager.CloseTab(tab.Id), 20, 10);
            closeBtn.Visibility = isFocused ? Visibility.Visible : Visibility.Collapsed;
            rightBtns.Children.Add(closeBtn);
            Grid.SetColumn(rightBtns, 2);
            grid.Children.Add(rightBtns);

            var row = new Border
            {
                MinHeight = isFocused && _manager.Settings.ShowAddressOnTab && !tab.IsBlank ? 40 : 32,
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(9, 4, 6, 4),
                Margin = new Thickness(0, 1, 0, 1),
                Background = isFocused ? ThemeManager.GlassWashBrush : (isLive ? ThemeManager.GlassHoverBrush : Brushes.Transparent),
                BorderBrush = isFocused ? ThemeManager.GlassBorderBrush : Brushes.Transparent,
                BorderThickness = new Thickness(1),
                Opacity = tab.IsSleeping ? 0.6 : 1.0,
                Cursor = Cursors.Hand,
                Child = grid
            };
            row.MouseEnter += (_, __) => { if (!isFocused) row.Background = ThemeManager.GlassHoverBrush; closeBtn.Visibility = Visibility.Visible; };
            row.MouseLeave += (_, __) => { if (!isFocused) { row.Background = isLive ? ThemeManager.GlassHoverBrush : Brushes.Transparent; closeBtn.Visibility = Visibility.Collapsed; } };
            row.MouseDown += (_, e) =>
            {
                if (e.MiddleButton == MouseButtonState.Pressed) { e.Handled = true; _manager.CloseTab(tab.Id); return; }
                if (e.LeftButton == MouseButtonState.Pressed) { _draggingTabId = tab.Id; _tabDragStartPoint = e.GetPosition(this); }
            };
            row.MouseMove += (_, e) =>
            {
                if (_draggingTabId == tab.Id && e.LeftButton == MouseButtonState.Pressed)
                {
                    var pos = e.GetPosition(this);
                    if (Math.Abs(pos.Y - _tabDragStartPoint.Y) > 10)
                    {
                        DragDrop.DoDragDrop(row, tab.Id, DragDropEffects.Move);
                        _draggingTabId = null;
                    }
                }
            };
            row.AllowDrop = true;
            row.Drop += (_, e) =>
            {
                if (e.Data.GetDataPresent(typeof(string)))
                {
                    string srcId = e.Data.GetData(typeof(string)) as string;
                    if (!string.IsNullOrEmpty(srcId) && srcId != tab.Id) _manager.MoveTabOrder(srcId, tab.Id);
                }
            };
            row.MouseLeftButtonUp += (_, e) =>
            {
                _draggingTabId = null;
                if (e.ClickCount >= 2 && isFocused) PromptRenameTab(tab);
                else _manager.SelectTab(tab.Id);
            };
            row.ContextMenu = BuildTabContextMenu(tab);
            return row;
        }

        private UIElement BuildSpacesStrip(bool iconOnly)
        {
            var panel = new WrapPanel { Margin = new Thickness(2, 0, 2, 6), HorizontalAlignment = iconOnly ? HorizontalAlignment.Center : HorizontalAlignment.Left };
            foreach (var sp in _manager.ProfileSpaces)
            {
                bool active = sp.Id == _manager.ActiveSpaceId;
                Color c = (sp.ColorIndex > 0 && sp.ColorIndex < ThemeManager.SpaceColors.Length)
                    ? ThemeManager.SpaceColors[sp.ColorIndex]
                    : ThemeManager.MutedColor;
                var dot = new Border
                {
                    Width = 8,
                    Height = 8,
                    CornerRadius = new CornerRadius(4),
                    Background = ThemeManager.Frozen(c),
                    VerticalAlignment = VerticalAlignment.Center
                };
                var content = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                content.Children.Add(dot);
                if (!iconOnly)
                {
                    content.Children.Add(new TextBlock
                    {
                        Text = sp.Name,
                        FontFamily = UiKit.UiFont,
                        FontSize = 11.5,
                        FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal,
                        Foreground = active ? ThemeManager.InkBrush : ThemeManager.MutedBrush,
                        Margin = new Thickness(5, 0, 0, 0)
                    });
                }
                var pill = new Border
                {
                    CornerRadius = new CornerRadius(8),
                    Padding = iconOnly ? new Thickness(7) : new Thickness(8, 4, 8, 4),
                    Margin = new Thickness(0, 0, 4, 4),
                    Background = active ? ThemeManager.GlassWashBrush : Brushes.Transparent,
                    BorderBrush = active ? ThemeManager.GlassBorderBrush : Brushes.Transparent,
                    BorderThickness = new Thickness(1),
                    Cursor = Cursors.Hand,
                    ToolTip = sp.Name,
                    Child = content
                };
                pill.MouseLeftButtonUp += (_, __) => _manager.SwitchSpace(sp.Id);
                if (sp.Id != SpaceModel.DefaultId)
                {
                    var cm = new ContextMenu();
                    AddMenuItem(cm, $"Delete Space \"{sp.Name}\"", () => _manager.DeleteSpace(sp.Id));
                    pill.ContextMenu = cm;
                }
                panel.Children.Add(pill);
            }

            if (!iconOnly) panel.Children.Add(UiKit.MakeIconButton(Icons.Plus, "New Space", PromptCreateSpace, 24, 11));
            return panel;
        }

        private UIElement BuildSidebarFooterActions(bool iconOnly)
        {
            if (iconOnly)
            {
                var st = new StackPanel { Orientation = Orientation.Vertical, HorizontalAlignment = HorizontalAlignment.Center };
                st.Children.Add(UiKit.MakeIconButton(Icons.Plus, "New Tab (Ctrl+T)", () => _manager.NewTab("", false, true), 28, 13));
                st.Children.Add(UiKit.MakeIconButton(Icons.Settings, "Settings (Ctrl+,)", () => OpenPanel(PanelKind.Settings), 28, 13));
                return st;
            }

            var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left };
            bool downloading = _manager.Downloads.Any(d => d.State == "InProgress");
            bool playingMedia = _manager.GetMediaTabs().Any();
            bar.Children.Add(UiKit.MakeIconButton(Icons.Bookmark, "Bookmarks", () => OpenPanel(PanelKind.Bookmarks), 28, 13));
            bar.Children.Add(UiKit.MakeIconButton(Icons.History, "History (Ctrl+H)", () => OpenPanel(PanelKind.History), 28, 13));
            bar.Children.Add(UiKit.MakeIconButton(Icons.Download, "Downloads (Ctrl+J)", () => OpenPanel(PanelKind.Downloads), 28, 13, downloading ? ThemeManager.AccentBrush : null));
            bar.Children.Add(UiKit.MakeIconButton(Icons.Key, "Passwords (Ctrl+Alt+L)", () => OpenPanel(PanelKind.Passwords), 28, 13));
            if (playingMedia)
            {
                bar.Children.Add(UiKit.MakeIconButton(Icons.Volume, "What's playing", OpenWhatsPlaying, 28, 13, ThemeManager.AccentBrush));
            }
            bar.Children.Add(UiKit.MakeIconButton(Icons.Settings, "Settings (Ctrl+,)", () => OpenPanel(PanelKind.Settings), 28, 13));
            return bar;
        }

        private void RenderTopTabsBar()
        {
            var s = _manager.Settings;
            double h = s.CompactTopStrip ? Metrics.CompactTopStripHeight : Metrics.TopStripHeight - 8;
            _topTabsBar.Height = h;
            _topTabsBar.Padding = new Thickness(10, 0, 10, 0);
            _topTabsBar.BorderThickness = new Thickness(0, 0, 0, 1);
            _topTabsBar.BorderBrush = ThemeManager.GlassBorderBrush;
            _topTabsBar.Background = GetChromeFrameBrush(false, _manager.ActiveSpace.ColorIndex);

            var tabsScroll = new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalAlignment = VerticalAlignment.Center
            };
            var tabsRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            foreach (var tab in _manager.CurrentTabs.Where(t => t.IsPinned)) tabsRow.Children.Add(BuildPinnedSquare(tab));
            foreach (var tab in _manager.CurrentTabs.Where(t => !t.IsPinned)) tabsRow.Children.Add(BuildTopStripTab(tab));
            tabsRow.Children.Add(UiKit.MakeIconButton(Icons.Plus, "New Tab (Ctrl+T)", () => _manager.NewTab("", false, true), 26, 12));
            tabsScroll.Content = tabsRow;

            _topTabsBar.Child = tabsScroll;
        }

        private Border BuildTopStripTab(TabModel tab)
        {
            bool isFocused = _manager.ActiveTab?.Id == tab.Id;
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var mark = UiKit.MakeTabMark(tab, 14, _host.FaviconCache, _manager.Settings.ShowLettersInsteadOfIcons);
            mark.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            grid.Children.Add(mark);

            var title = new TextBlock
            {
                Text = tab.DisplayTitle,
                FontFamily = UiKit.UiFont,
                FontSize = 12,
                FontWeight = isFocused ? FontWeights.Medium : FontWeights.Normal,
                Foreground = isFocused ? ThemeManager.InkBrush : ThemeManager.MutedBrush,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(title, 1);
            grid.Children.Add(title);

            var closeBtn = UiKit.MakeIconButton(Icons.Close, "Close", () => _manager.CloseTab(tab.Id), 18, 9);
            closeBtn.Visibility = isFocused ? Visibility.Visible : Visibility.Collapsed;
            Grid.SetColumn(closeBtn, 2);
            grid.Children.Add(closeBtn);

            double tabW = Math.Max(90, Math.Min(Metrics.TabWidth, (Width - 380) / Math.Max(1, _manager.CurrentTabs.Count)));
            var b = new Border
            {
                Width = tabW,
                Height = 28,
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(9, 0, 6, 0),
                Margin = new Thickness(0, 0, 3, 0),
                Background = isFocused ? ThemeManager.GlassWashBrush : Brushes.Transparent,
                BorderBrush = isFocused ? ThemeManager.GlassBorderBrush : Brushes.Transparent,
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                Child = grid
            };
            b.MouseEnter += (_, __) => { if (!isFocused) b.Background = ThemeManager.GlassHoverBrush; closeBtn.Visibility = Visibility.Visible; };
            b.MouseLeave += (_, __) => { if (!isFocused) { b.Background = Brushes.Transparent; closeBtn.Visibility = Visibility.Collapsed; } };
            b.MouseLeftButtonUp += (_, e) => { if (e.ClickCount >= 2 && isFocused) ShowOmnibox(false); else _manager.SelectTab(tab.Id); };
            b.MouseDown += (_, e) => { if (e.MiddleButton == MouseButtonState.Pressed) _manager.CloseTab(tab.Id); };
            b.ContextMenu = BuildTabContextMenu(tab);
            return b;
        }

        private void RenderBookmarksBar()
        {
            _bookmarksBar.Height = 30;
            _bookmarksBar.Padding = new Thickness(12, 0, 12, 0);
            _bookmarksBar.Background = GetChromeFrameBrush(false, _manager.ActiveSpace.ColorIndex);
            _bookmarksBar.BorderThickness = new Thickness(0, 0, 0, 1);
            _bookmarksBar.BorderBrush = ThemeManager.HairlineBrush;

            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            foreach (var b in _manager.Bookmarks.Take(14))
            {
                var tb = new TextBlock
                {
                    Text = b.Title,
                    FontFamily = UiKit.UiFont,
                    FontSize = 11.5,
                    Foreground = ThemeManager.MutedBrush,
                    MaxWidth = 130,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                var pill = new Border
                {
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(7, 3, 7, 3),
                    Margin = new Thickness(0, 0, 4, 0),
                    Background = Brushes.Transparent,
                    Cursor = Cursors.Hand,
                    ToolTip = b.Url,
                    Child = tb
                };
                pill.MouseEnter += (_, __) => { pill.Background = ThemeManager.HoverBrush; tb.Foreground = ThemeManager.InkBrush; };
                pill.MouseLeave += (_, __) => { pill.Background = Brushes.Transparent; tb.Foreground = ThemeManager.MutedBrush; };
                pill.MouseLeftButtonUp += (_, __) => NavigateActiveTab(b.Url);
                row.Children.Add(pill);
            }
            _bookmarksBar.Child = row;
        }

        private async Task SyncStageViewsAsync()
        {
            var visibleTabs = _manager.VisibleStageTabs;
            var split = _manager.ActiveSplit;
            if (visibleTabs.Count == 0) return;

            string activeId = _manager.ActiveTab?.Id ?? "";
            string nextSig = string.Join("|", visibleTabs.Select(t => $"{t.Id}:{t.IsBlank}:{t.Id == activeId}"))
                + "|" + _manager.Settings.SidebarMode
                + "|" + _manager.Settings.SidebarFolded
                + "|" + _manager.Settings.NewTabTheme
                + "|" + (_manager.Settings.NewTabSolidColorHex ?? "")
                + "|" + (_manager.Settings.NewTabThemeImagePath ?? "")
                + "|" + (split?.Ratios != null ? string.Join(",", split.Ratios) : "");

            if (nextSig == _renderedStageSignature && _stageGrid.Children.Count > 0)
            {
                return;
            }
            _renderedStageSignature = nextSig;

            foreach (UIElement existing in _stageGrid.Children)
            {
                if (existing is Border b) b.Child = null;
            }
            if (_newTabSurface.Parent is Decorator oldNt) oldNt.Child = null;

            _stageGrid.Children.Clear();
            _stageGrid.ColumnDefinitions.Clear();

            for (int i = 0; i < visibleTabs.Count; i++)
            {
                if (i > 0) _stageGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
                double ratio = (split != null && split.Ratios != null && i < split.Ratios.Count) ? split.Ratios[i] : 1.0;
                _stageGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.15, ratio), GridUnitType.Star) });
            }

            for (int i = 0; i < visibleTabs.Count; i++)
            {
                int colIdx = i * 2;
                var tab = visibleTabs[i];
                bool isMulti = visibleTabs.Count > 1;
                bool isFocused = tab.Id == _manager.ActiveTab?.Id;

                if (i > 0)
                {
                    var splitter = new GridSplitter
                    {
                        Width = 6,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Stretch,
                        Background = GetChromeFrameBrush(true, _manager.ActiveSpace.ColorIndex),
                        ResizeDirection = GridResizeDirection.Columns
                    };
                    splitter.DragCompleted += (_, __) =>
                    {
                        if (split != null)
                        {
                            var ratios = new List<double>();
                            for (int p = 0; p < visibleTabs.Count; p++) ratios.Add(_stageGrid.ColumnDefinitions[p * 2].ActualWidth);
                            double sum = ratios.Sum();
                            if (sum > 0) _manager.SetSplitRatios(split, ratios.Select(r => r / sum).ToList());
                            UpdateAllWebClips();
                        }
                    };
                    Grid.SetColumn(splitter, colIdx - 1);
                    _stageGrid.Children.Add(splitter);
                }

                double cornerR = _manager.Settings.SidebarMode ? Metrics.CardRadius : 0;
                var paneContainer = new Border
                {
                    CornerRadius = new CornerRadius(cornerR),
                    BorderThickness = new Thickness(isMulti ? 1.5 : 0),
                    BorderBrush = isFocused ? ThemeManager.AccentBrush : ThemeManager.GlassBorderBrush,
                    Background = GetNewTabSurfaceBrush()
                };

                UIElement paneBody = null;
                if (tab.IsBlank)
                {
                    if (isFocused)
                    {
                        _newTabLogoHost.Child = UiKit.MakeSiftLogo(28, ThemeManager.FaintBrush);
                        _newTabOmnibox.ApplyTheme();
                        _newTabSurface.Background = GetNewTabSurfaceBrush();
                        paneBody = _newTabSurface;
                        if (_lastBlankAnimatedTabId != tab.Id)
                        {
                            _lastBlankAnimatedTabId = tab.Id;
                            Motion.SlideFadeIn(_newTabSurface, 0, 8, Motion.FastMs);
                            _newTabOmnibox.Prepare("", false);
                        }
                    }
                    else
                    {
                        paneBody = new Grid();
                    }
                }
                else
                {
                    if (isFocused) _lastBlankAnimatedTabId = null;
                    var wv = _host.GetOrCreateViewControl(tab);
                    if (wv != null)
                    {
                        if (wv.Parent is Decorator oldParent) oldParent.Child = null;
                        else if (wv.Parent is Panel oldPanel) oldPanel.Children.Remove(wv);
                        paneBody = wv;
                        if (wv.Tag == null)
                        {
                            wv.Tag = tab.Id;
                            wv.GotFocus += (_, __) => { if (_manager.ActiveTab?.Id != tab.Id) _manager.SelectTab(tab.Id); };
                            wv.SizeChanged += (_, __) => UpdateWebClip(wv);
                        }
                    }
                }

                if (isMulti)
                {
                    var paneDock = new DockPanel { LastChildFill = true };
                    var paneHeader = new Border
                    {
                        Height = 26,
                        CornerRadius = cornerR > 1.5 ? new CornerRadius(cornerR - 1.5, cornerR - 1.5, 0, 0) : new CornerRadius(0),
                        Background = isFocused ? ThemeManager.GlassCardBrush : ThemeManager.GlassSurfaceBrush,
                        BorderBrush = ThemeManager.HairlineBrush,
                        BorderThickness = new Thickness(0, 0, 0, 1),
                        Padding = new Thickness(10, 0, 4, 0)
                    };
                    var headerGrid = new Grid();
                    headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                    var titleTap = new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        VerticalAlignment = VerticalAlignment.Center,
                        Background = Brushes.Transparent,
                        Cursor = Cursors.Hand
                    };
                    string paneTabId = tab.Id;
                    titleTap.MouseLeftButtonDown += (_, e) =>
                    {
                        if (_manager.ActiveTab?.Id != paneTabId) _manager.SelectTab(paneTabId);
                        e.Handled = true;
                    };
                    titleTap.Children.Add(new Border
                    {
                        Width = 6,
                        Height = 6,
                        CornerRadius = new CornerRadius(3),
                        Background = isFocused ? ThemeManager.AccentBrush : ThemeManager.FaintBrush,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(0, 0, 7, 0)
                    });
                    titleTap.Children.Add(new TextBlock
                    {
                        Text = !string.IsNullOrWhiteSpace(tab.CustomName) ? tab.CustomName : (tab.IsBlank ? "New Tab" : tab.DisplayTitle),
                        FontFamily = UiKit.UiFont,
                        FontSize = 11.5,
                        FontWeight = isFocused ? FontWeights.Medium : FontWeights.Normal,
                        Foreground = isFocused ? ThemeManager.InkBrush : ThemeManager.MutedBrush,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        VerticalAlignment = VerticalAlignment.Center
                    });
                    Grid.SetColumn(titleTap, 0);
                    headerGrid.Children.Add(titleTap);

                    var closeSplitBtn = UiKit.MakeIconButton(
                        Icons.Close,
                        "Close split view",
                        () => _manager.ExitSplitPane(paneTabId),
                        20,
                        9,
                        ThemeManager.InkBrush);
                    closeSplitBtn.VerticalAlignment = VerticalAlignment.Center;
                    closeSplitBtn.HorizontalAlignment = HorizontalAlignment.Right;
                    Grid.SetColumn(closeSplitBtn, 1);
                    headerGrid.Children.Add(closeSplitBtn);

                    paneHeader.Child = headerGrid;
                    DockPanel.SetDock(paneHeader, Dock.Top);
                    paneDock.Children.Add(paneHeader);

                    var bodyHost = new Border { Background = Brushes.Transparent };
                    if (paneBody != null) bodyHost.Child = paneBody;
                    paneDock.Children.Add(bodyHost);
                    paneContainer.Child = paneDock;
                }
                else if (paneBody != null)
                {
                    paneContainer.Child = paneBody;
                }

                Grid.SetColumn(paneContainer, colIdx);
                _stageGrid.Children.Add(paneContainer);
            }

            _stageGrid.UpdateLayout();
            foreach (var tab in visibleTabs)
            {
                if (!tab.IsBlank && !IsClosed)
                {
                    await _host.EnsureInitializedAsync(tab);
                }
            }

            _ = Dispatcher.BeginInvoke(new Action(UpdateAllWebClips), DispatcherPriority.Loaded);
        }

        private Brush GetNewTabSurfaceBrush()
        {
            switch (_manager.Settings.NewTabTheme)
            {
                case NewTabThemeKind.WarmPaper:
                    return ThemeManager.Frozen(ThemeManager.IsDark ? Color.FromRgb(32, 30, 27) : Color.FromRgb(250, 247, 240));
                case NewTabThemeKind.SoftMist:
                    return new LinearGradientBrush(
                        ThemeManager.IsDark ? Color.FromRgb(26, 30, 38) : Color.FromRgb(239, 244, 250),
                        ThemeManager.IsDark ? Color.FromRgb(22, 22, 26) : Color.FromRgb(255, 255, 255), 45);
                case NewTabThemeKind.DuskHorizon:
                    return new LinearGradientBrush(
                        ThemeManager.IsDark ? Color.FromRgb(38, 25, 38) : Color.FromRgb(250, 236, 230),
                        ThemeManager.IsDark ? Color.FromRgb(20, 22, 32) : Color.FromRgb(236, 240, 250), 60);
                case NewTabThemeKind.SolidColor:
                    try
                    {
                        var c = (Color)ColorConverter.ConvertFromString(_manager.Settings.NewTabSolidColorHex ?? "#F5EFE2");
                        return ThemeManager.Frozen(c);
                    }
                    catch { return ThemeManager.GroundBrush; }
                case NewTabThemeKind.CustomImage:
                    if (!string.IsNullOrEmpty(_manager.Settings.NewTabThemeImagePath) && System.IO.File.Exists(_manager.Settings.NewTabThemeImagePath))
                    {
                        try
                        {
                            return new ImageBrush(new BitmapImage(new Uri(_manager.Settings.NewTabThemeImagePath)))
                            {
                                Stretch = Stretch.UniformToFill
                            };
                        }
                        catch { }
                    }
                    return ThemeManager.GroundBrush;
                default:
                    return ThemeManager.GroundBrush;
            }
        }

        private void UpdateAllWebClips()
        {
            foreach (var tab in _manager.VisibleStageTabs)
            {
                if (!tab.IsBlank && _host.TryGetView(tab.Id, out var wv)) UpdateWebClip(wv);
            }
        }

        private void UpdateWebClip(WebView2 wv)
        {
            bool rounded = _manager.Settings.SidebarMode && !_manager.Settings.SidebarFolded;
            _host.ApplyRoundedClip(wv, this, rounded);
        }

        private StackPanel BuildWindowControls()
        {
            string maxIcon = WindowState == WindowState.Maximized ? Icons.MaximizeRestore : Icons.Maximize;
            string maxTip = WindowState == WindowState.Maximized ? "Restore" : "Maximize";
            var panel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            panel.Children.Add(UiKit.MakeIconButton(Icons.Minimize, "Minimize",
                () => WindowState = WindowState.Minimized, 28, 10));
            var maxBtn = UiKit.MakeIconButton(maxIcon, maxTip,
                () => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized, 28, 10);
            maxBtn.Margin = new Thickness(2, 0, 2, 0);
            panel.Children.Add(maxBtn);
            panel.Children.Add(UiKit.MakeIconButton(Icons.Close, "Close", Close, 28, 10, null,
                ThemeManager.Frozen(Color.FromRgb(196, 43, 28)), Brushes.White));
            return panel;
        }

        private void AttachWindowDrag(UIElement el)
        {
            el.MouseLeftButtonDown += (_, e) =>
            {
                if (e.OriginalSource == el)
                {
                    if (e.ClickCount == 2) WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
                    else if (e.LeftButton == MouseButtonState.Pressed) DragMove();
                }
            };
        }

        private ContextMenu BuildTabContextMenu(TabModel tab)
        {
            var cm = new ContextMenu();
            AddMenuItem(cm, tab.IsPinned ? "Unpin Tab" : "Pin Tab", () => _manager.PinTab(tab.Id));
            AddMenuItem(cm, "Duplicate Tab", () => _manager.DuplicateTab(tab.Id));
            AddMenuItem(cm, "Rename Tab...", () => PromptRenameTab(tab));
            AddMenuItem(cm, "Split with Current Page", () => _manager.SplitCurrentTab(tab.Id));
            AddMenuItem(cm, tab.KeepAwake ? "Allow Tab to Sleep" : "Keep Tab Awake", () => _manager.ToggleKeepAwake(tab.Id));
            if (tab.IsWebInitialized && !tab.IsBlank)
                AddMenuItem(cm, "Sleep Tab Now", () => _manager.SleepTabNow(tab.Id));
            AddMenuItem(cm, tab.IsMuted ? "Unmute Tab" : "Mute Tab", () => ToggleMuteTab(tab));

            var pfMenu = new MenuItem { Header = "Pin Folder" };
            var newPf = new MenuItem { Header = "New Pin Folder..." };
            newPf.Click += (_, __) =>
            {
                string name = SimplePrompt("New Pin Folder", "Folder name:", "Daily");
                if (!string.IsNullOrWhiteSpace(name))
                {
                    var pf = _manager.CreatePinFolder(name);
                    _manager.AssignPinToFolder(tab.Id, pf.Id);
                }
            };
            pfMenu.Items.Add(newPf);
            var newLive = new MenuItem { Header = "New Live RSS Folder..." };
            newLive.Click += (_, __) =>
            {
                string url = SimplePrompt("New Live Folder", "RSS / Atom feed URL:", "https://news.ycombinator.com/rss");
                if (!string.IsNullOrWhiteSpace(url))
                {
                    _manager.CreatePinFolder(AddressParser.Pretty(url), url);
                    _ = _manager.RefreshLiveFoldersAsync();
                }
            };
            pfMenu.Items.Add(newLive);
            foreach (var pf in _manager.CurrentPinFolders)
            {
                var item = new MenuItem { Header = pf.Title };
                item.Click += (_, __) => _manager.AssignPinToFolder(tab.Id, pf.Id);
                pfMenu.Items.Add(item);
            }
            cm.Items.Add(pfMenu);

            if (_manager.Settings.TabGroupsEnabled && !tab.IsPinned)
            {
                var grpMenu = new MenuItem { Header = "Tab Group" };
                var newGrp = new MenuItem { Header = "New Group..." };
                newGrp.Click += (_, __) => _manager.CreateGroup("Group " + (_manager.CurrentGroups.Count + 1), tab.Id);
                grpMenu.Items.Add(newGrp);
                foreach (var g in _manager.CurrentGroups)
                {
                    var item = new MenuItem { Header = g.Title };
                    item.Click += (_, __) => _manager.AssignTabToGroup(tab.Id, g.Id);
                    grpMenu.Items.Add(item);
                }
                if (!string.IsNullOrEmpty(tab.GroupId))
                {
                    var rem = new MenuItem { Header = "Remove from Group" };
                    rem.Click += (_, __) => _manager.AssignTabToGroup(tab.Id, null);
                    grpMenu.Items.Add(rem);
                }
                cm.Items.Add(grpMenu);
            }

            cm.Items.Add(new Separator());
            AddMenuItem(cm, "Close Tab", () => _manager.CloseTab(tab.Id));
            AddMenuItem(cm, "Close Other Tabs", () => _manager.CloseOtherTabs(tab.Id));
            return cm;
        }

        private static void AddMenuItem(ContextMenu cm, string header, Action onClick)
        {
            var mi = new MenuItem { Header = header };
            mi.Click += (_, __) => onClick();
            cm.Items.Add(mi);
        }

        private bool HandleGlobalShortcut(Key key, ModifierKeys mods)
        {
            bool ctrl = mods.HasFlag(ModifierKeys.Control);
            bool shift = mods.HasFlag(ModifierKeys.Shift);
            bool alt = mods.HasFlag(ModifierKeys.Alt);

            if (key == Key.F12 || (ctrl && shift && key == Key.I)) { OpenDevTools(); return true; }
            if (key == Key.F5) { ReloadOrStop(ctrl); return true; }
            if (alt && key == Key.Left && !ctrl) { GoBack(); return true; }
            if (alt && key == Key.Right && !ctrl) { GoForward(); return true; }

            if (ctrl && !alt && !shift)
            {
                switch (key)
                {
                    case Key.L: ShowOmnibox(false); return true;
                    case Key.K: ShowOmnibox(true); return true;
                    case Key.T: _manager.NewTab("", false, true); return true;
                    case Key.W: if (_manager.ActiveTab != null) _manager.CloseTab(_manager.ActiveTab.Id); return true;
                    case Key.Z:
                        if (_manager.Settings.CtrlZReopensClosedTab && !(Keyboard.FocusedElement is TextBox) && _manager.ActiveTab?.IsHidingElements != true)
                        {
                            _manager.ReopenClosedTab();
                            return true;
                        }
                        break;
                    case Key.D: if (_manager.ActiveTab != null) _manager.DuplicateTab(_manager.ActiveTab.Id); return true;
                    case Key.R: ReloadOrStop(false); return true;
                    case Key.S: ToggleSidebarFold(); return true;
                    case Key.F: OpenFindBar(); return true;
                    case Key.H:
                    case Key.Y: OpenPanel(PanelKind.History); return true;
                    case Key.J: OpenPanel(PanelKind.Downloads); return true;
                    case Key.OemComma: OpenPanel(PanelKind.Settings); return true;
                    case Key.Tab: _tabSwitcher.Step(_manager.GetMruTabs(), false); return true;
                    case Key.OemPlus: ZoomActive(0.1); return true;
                    case Key.OemMinus: ZoomActive(-0.1); return true;
                    case Key.D0: ResetZoomActive(); return true;
                }
                if (key >= Key.D1 && key <= Key.D9) { _manager.SelectTabByIndex((key - Key.D1) + 1); return true; }
            }

            if (ctrl && shift && !alt)
            {
                switch (key)
                {
                    case Key.T: _manager.ReopenClosedTab(); return true;
                    case Key.N: _manager.NewTab("", isPrivate: true, activate: true); return true;
                    case Key.S: ToggleSidebarMode(); return true;
                    case Key.R: ToggleReaderMode(); return true;
                    case Key.H: StartElementPicker(); return true;
                    case Key.U: OpenPanel(PanelKind.HiddenElements); return true;
                    case Key.D: ToggleDuskCurrentSite(); return true;
                    case Key.P: TriggerPip(); return true;
                    case Key.B: BookmarkCurrentPage(); return true;
                    case Key.C: CopyCurrentUrl(clean: true); return true;
                    case Key.V: PasteAndGo(); return true;
                    case Key.Tab: _tabSwitcher.Step(_manager.GetMruTabs(), true); return true;
                }
            }

            if (ctrl && alt && !shift)
            {
                switch (key)
                {
                    case Key.N: _manager.SplitCurrentTab(); return true;
                    case Key.L: OpenPanel(PanelKind.Passwords); return true;
                    case Key.R: ReloadOrStop(true); return true;
                    case Key.Left: _manager.FocusSplitDelta(-1); return true;
                    case Key.Right: _manager.FocusSplitDelta(1); return true;
                }
                if (key >= Key.D1 && key <= Key.D9) { _manager.SwitchSpaceByIndex(key - Key.D1); return true; }
            }

            if (alt && !ctrl && !shift && key >= Key.D1 && key <= Key.D9)
            {
                _manager.SwitchSpaceByIndex(key - Key.D1);
                return true;
            }

            return false;
        }

        private void ExecuteCommand(string cmdId)
        {
            switch (cmdId)
            {
                case "view.reader": ToggleReaderMode(); break;
                case "view.hide": StartElementPicker(); break;
                case "view.hidden": OpenPanel(PanelKind.HiddenElements); break;
                case "view.style": OpenPanel(PanelKind.SiteStyle); break;
                case "view.dusk": ToggleDuskCurrentSite(); break;
                case "view.translate": _ = _host.TranslateTabAsync(_manager.ActiveTab); break;
                case "view.capture": CaptureCurrentPage(); break;
                case "view.pip": TriggerPip(); break;
                case "view.sidebar": ToggleSidebarMode(); break;
                case "view.fold": ToggleSidebarFold(); break;
                case "view.glass":
                    _manager.Settings.GlassWindow = !_manager.Settings.GlassWindow;
                    _manager.SaveSettings();
                    WindowsAuth.ApplyGlassBackdrop(this, _manager.Settings.GlassWindow);
                    RefreshAll();
                    break;
                case "tabs.split": _manager.SplitCurrentTab(); break;
                case "tabs.pin": if (_manager.ActiveTab != null) _manager.PinTab(_manager.ActiveTab.Id); break;
                case "tabs.private": _manager.NewTab("", true, true); break;
                case "tabs.playing": OpenWhatsPlaying(); break;
                case "tabs.archived": OpenPanel(PanelKind.Archived); break;
                case "bookmarks.add": BookmarkCurrentPage(); break;
                case "file.import": OpenPanel(PanelKind.Import); break;
                case "app.passwords": OpenPanel(PanelKind.Passwords); break;
                case "app.extensions": OpenPanel(PanelKind.Extensions); break;
                case "app.settings": OpenPanel(PanelKind.Settings); break;
                case "view.devtools": OpenDevTools(); break;
            }
        }

        private void NavigateActiveTab(string url)
        {
            var tab = _manager.ActiveTab;
            if (tab == null || string.IsNullOrWhiteSpace(url)) return;
            _ = NavigateTab(tab, url);
        }

        private async Task NavigateTab(TabModel tab, string url)
        {
            bool wasBlank = tab.IsBlank;
            tab.Url = url;
            tab.IsLoading = true;
            tab.IsSleeping = false;
            if (wasBlank)
            {
                await SyncStageViewsAsync();
                RenderChromeOnly();
                return;
            }
            if (_host.TryGetView(tab.Id, out var wv) && wv.CoreWebView2 != null) wv.CoreWebView2.Navigate(url);
            else await SyncStageViewsAsync();
            RenderChromeOnly();
        }

        private void ShowOmnibox(bool tabsOnly)
        {
            var tab = _manager.ActiveTab;
            string initial = tabsOnly || tab == null || tab.IsBlank ? "" : AddressParser.Editable(tab.Url);
            _omnibox.ShowOmnibox(initial, tabsOnly, _manager.Settings.CommandBarHidesPage);
        }

        private void OpenSiteCardFromHeader()
        {
            var tab = _manager.ActiveTab;
            if (tab == null || tab.IsBlank) { ShowOmnibox(false); return; }
            Point pt = _topAddressBorder.PointToScreen(new Point(0, _topAddressBorder.ActualHeight + 6));
            _siteCard.ShowAt(tab, pt);
        }

        private void OpenWhatsPlaying()
        {
            Point pt = (_manager.Settings.SidebarMode && !_manager.Settings.SidebarFolded)
                ? _sidebarHost.PointToScreen(new Point(14, Math.Max(120, ActualHeight - 48)))
                : _topBar.PointToScreen(new Point(Math.Max(16, ActualWidth - 360), 48));
            _whatsPlaying.ShowAt(pt);
        }

        private async void HandleSiteCardAction(string action)
        {
            var tab = _manager.ActiveTab;
            if (tab == null) return;
            string host = ShieldBlocker.ExtractNormalizedHost(tab.Url);

            switch (action)
            {
                case "copy-clean": CopyCurrentUrl(true); break;
                case "copy-md": if (!tab.IsBlank) Clipboard.SetText(CleanLinks.FormatMarkdownLink(tab.DisplayTitle, tab.Url)); break;
                case "zoom-in": ZoomActive(0.1); break;
                case "zoom-out": ZoomActive(-0.1); break;
                case "toggle-shield":
                    if (!string.IsNullOrEmpty(host))
                    {
                        if (ShieldBlocker.IsActiveForPage(tab.Url, _manager.Settings))
                            _manager.Settings.ShieldPausedHosts.Add(host);
                        else
                            _manager.Settings.ShieldPausedHosts.RemoveAll(h => string.Equals(h, host, StringComparison.OrdinalIgnoreCase));
                        _manager.SaveSettings();
                        if (_host.TryGetView(tab.Id, out var wv) && wv.CoreWebView2 != null)
                            await _host.RefreshDynamicPageScriptsAsync(wv.CoreWebView2, tab);
                    }
                    break;
                case "toggle-dusk": ToggleDuskCurrentSite(); break;
                case "toggle-reader": ToggleReaderMode(); break;
                case "toggle-awake": _manager.ToggleKeepAwake(tab.Id); break;
                case "hide-elements": StartElementPicker(); break;
                case "manage-hidden": OpenPanel(PanelKind.HiddenElements); break;
                case "edit-site-style": OpenPanel(PanelKind.SiteStyle); break;
                case "translate-page": await _host.TranslateTabAsync(tab); break;
                case "toggle-always-translate":
                    if (!string.IsNullOrEmpty(host))
                    {
                        if (_manager.Settings.AlwaysTranslateHosts.Exists(h => string.Equals(h, host, StringComparison.OrdinalIgnoreCase)))
                            _manager.Settings.AlwaysTranslateHosts.RemoveAll(h => string.Equals(h, host, StringComparison.OrdinalIgnoreCase));
                        else
                        {
                            _manager.Settings.AlwaysTranslateHosts.Add(host);
                            await _host.TranslateTabAsync(tab);
                        }
                        _manager.SaveSettings();
                    }
                    break;
                case "capture-page": CaptureCurrentPage(); break;
                case "devtools": OpenDevTools(); break;
            }
        }

        private async void CaptureCurrentPage()
        {
            string file = await _host.CapturePagePngAsync(_manager.ActiveTab);
            if (!string.IsNullOrEmpty(file))
            {
                _statusPillText.Text = "Captured & copied: " + System.IO.Path.GetFileName(file);
                _statusPill.Visibility = Visibility.Visible;
            }
        }

        private async void GoBack()
        {
            var tab = _manager.ActiveTab;
            if (tab == null) return;
            if (tab.IsSleeping)
            {
                // Wake the tab first; history is restored via WebView2 session
                tab.IsSleeping = false;
                await SyncStageViewsAsync();
                if (_host.TryGetView(tab.Id, out var wvSleep))
                    await _host.EnsureInitializedAsync(tab);
                // After wake, navigate back if the core is ready
                if (_host.TryGetView(tab.Id, out var wvWake) && wvWake.CoreWebView2 != null)
                {
                    if (wvWake.CoreWebView2.CanGoBack) wvWake.CoreWebView2.GoBack();
                }
                return;
            }
            if (!_host.TryGetView(tab.Id, out var wv)) return;
            if (wv.CoreWebView2 == null)
            {
                await _host.EnsureInitializedAsync(tab);
                if (!_host.TryGetView(tab.Id, out wv) || wv.CoreWebView2 == null) return;
            }
            if (wv.CoreWebView2.CanGoBack) wv.CoreWebView2.GoBack();
            else if (_manager.Settings.SwipeBackClosesTab && tab.OpenedFromLink) _manager.CloseTab(tab.Id);
        }

        private async void GoForward()
        {
            var tab = _manager.ActiveTab;
            if (tab == null) return;
            if (tab.IsSleeping)
            {
                tab.IsSleeping = false;
                await SyncStageViewsAsync();
                await _host.EnsureInitializedAsync(tab);
            }
            if (!_host.TryGetView(tab.Id, out var wv)) return;
            if (wv.CoreWebView2 == null) await _host.EnsureInitializedAsync(tab);
            if (_host.TryGetView(tab.Id, out wv) && wv.CoreWebView2?.CanGoForward == true)
                wv.CoreWebView2.GoForward();
        }

        private void ReloadOrStop(bool ignoreCache = false)
        {
            var tab = _manager.ActiveTab;
            if (tab == null || !_host.TryGetView(tab.Id, out var wv) || wv.CoreWebView2 == null) return;
            if (tab.IsLoading) wv.CoreWebView2.Stop();
            else if (ignoreCache) _ = wv.CoreWebView2.ExecuteScriptAsync("location.reload(true)");
            else wv.CoreWebView2.Reload();
        }

        private void ToggleSidebarMode()
        {
            _manager.Settings.SidebarMode = !_manager.Settings.SidebarMode;
            _manager.Settings.SidebarFolded = false;
            _manager.SaveSettings();
            RefreshAll();
            if (_manager.Settings.SidebarMode)
                Motion.SlideFadeIn(_sidebarHost, _manager.Settings.SidebarSide == SidebarSide.Left ? -16 : 16, 0, Motion.StandardMs);
            else
                Motion.SlideFadeIn(_topTabsBar, 0, -6, Motion.FastMs);
            UpdateAllWebClips();
        }

        private void ToggleSidebarFold()
        {
            if (!_manager.Settings.SidebarMode)
            {
                _manager.Settings.SidebarMode = true;
                _manager.Settings.SidebarFolded = false;
            }
            else
            {
                _manager.Settings.SidebarFolded = !_manager.Settings.SidebarFolded;
            }
            _manager.SaveSettings();
            RefreshAll();
            if (!_manager.Settings.SidebarFolded)
                Motion.SlideFadeIn(_sidebarHost, _manager.Settings.SidebarSide == SidebarSide.Left ? -18 : 18, 0, Motion.StandardMs);
            UpdateAllWebClips();
        }

        private void ToggleMuteTab(TabModel tab)
        {
            _manager.ToggleMuteTab(tab.Id);
            if (_host.TryGetView(tab.Id, out var wv) && wv.CoreWebView2 != null) wv.CoreWebView2.IsMuted = tab.IsMuted;
        }

        private async void ToggleReaderMode()
        {
            var tab = _manager.ActiveTab;
            if (tab == null || tab.IsBlank || !_host.TryGetView(tab.Id, out var wv) || wv.CoreWebView2 == null) return;

            if (!tab.IsReaderActive)
            {
                try
                {
                    string rawAlt = await wv.CoreWebView2.ExecuteScriptAsync(ReaderMode.GetFindAlternateMarkdownScript());
                    string altHref = JsonStore.CreateSerializer().Deserialize<string>(rawAlt);
                    string md = await ReaderMode.TryFetchMarkdownTwinAsync(tab.Url, altHref);
                    if (!string.IsNullOrEmpty(md))
                    {
                        await wv.CoreWebView2.ExecuteScriptAsync(ReaderMode.GetPresentMarkdownScript(md, ThemeManager.IsDark, _manager.Settings.ReaderFollowsTheme));
                        tab.IsReaderActive = true;
                        return;
                    }
                }
                catch { }
            }

            string res = await wv.CoreWebView2.ExecuteScriptAsync(ReaderMode.GetToggleScript(ThemeManager.IsDark, _manager.Settings.ReaderFollowsTheme));
            tab.IsReaderActive = res != null && res.Contains("on");
        }

        private async void StartElementPicker()
        {
            var tab = _manager.ActiveTab;
            if (tab == null || tab.IsBlank || !_host.TryGetView(tab.Id, out var wv) || wv.CoreWebView2 == null) return;
            tab.IsHidingElements = true;
            await wv.CoreWebView2.ExecuteScriptAsync(CurtainHider.GetStartPickerScript());
        }

        private async void ToggleDuskCurrentSite()
        {
            var tab = _manager.ActiveTab;
            if (tab == null || tab.IsBlank || !_host.TryGetView(tab.Id, out var wv) || wv.CoreWebView2 == null) return;
            string host = ShieldBlocker.ExtractNormalizedHost(tab.Url);
            if (tab.IsPrivate || string.IsNullOrEmpty(host))
                tab.IsDuskForced = !tab.IsDuskForced;
            else
            {
                bool currentlyOn = DuskMode.ShouldApply(tab.Url, false, _manager.Settings, ThemeManager.IsDark);
                _manager.Settings.DuskHostOverrides[host] = !currentlyOn;
                _manager.SaveSettings();
            }
            await _host.RefreshDynamicPageScriptsAsync(wv.CoreWebView2, tab);
        }

        private async void TriggerPip()
        {
            var tab = _manager.ActiveTab;
            if (tab == null || tab.IsBlank || !_host.TryGetView(tab.Id, out var wv) || wv.CoreWebView2 == null) return;
            await wv.CoreWebView2.ExecuteScriptAsync(PageHelpers.PictureInPictureScript);
        }

        private void BookmarkCurrentPage()
        {
            var tab = _manager.ActiveTab;
            if (tab != null && !tab.IsBlank) _manager.ToggleBookmark(tab.Url, tab.DisplayTitle);
        }

        private void CopyCurrentUrl(bool clean)
        {
            var tab = _manager.ActiveTab;
            if (tab != null && !tab.IsBlank) Clipboard.SetText(clean ? CleanLinks.StripTracking(tab.Url) : tab.Url);
        }

        private void PasteAndGo()
        {
            if (!Clipboard.ContainsText()) return;
            string url = SearchEngines.ResolveNavigationUrl(Clipboard.GetText(), _manager.Settings);
            if (!string.IsNullOrEmpty(url)) NavigateActiveTab(url);
        }

        private void ZoomActive(double delta)
        {
            var tab = _manager.ActiveTab;
            if (tab == null) return;
            tab.ZoomFactor = Math.Max(0.4, Math.Min(3.0, Math.Round(tab.ZoomFactor + delta, 2)));
            if (_host.TryGetView(tab.Id, out var wv)) wv.ZoomFactor = tab.ZoomFactor;
            _manager.SetZoomForHost(tab.Url, tab.ZoomFactor);
            _manager.SaveSession();
        }

        private void ResetZoomActive()
        {
            var tab = _manager.ActiveTab;
            if (tab == null) return;
            tab.ZoomFactor = 1.0;
            if (_host.TryGetView(tab.Id, out var wv)) wv.ZoomFactor = 1.0;
            _manager.SetZoomForHost(tab.Url, 1.0);
            _manager.SaveSession();
        }

        private void OpenFindBar()
        {
            var tab = _manager.ActiveTab;
            if (tab == null || tab.IsBlank) return;
            Point topRight = _stageOuter.PointToScreen(new Point(_stageOuter.ActualWidth, 0));
            _findBar.ShowAtTopRight(topRight);
        }

        private void OpenDevTools()
        {
            var tab = _manager.ActiveTab;
            if (tab != null && _host.TryGetView(tab.Id, out var wv) && wv.CoreWebView2 != null)
                wv.CoreWebView2.OpenDevToolsWindow();
        }

        private void OpenPanel(PanelKind kind)
        {
            _sidePanels.OpenPanel(kind, _manager.ActiveTab?.Url ?? "");
        }

        private void ShowSavePasswordPrompt(string host, string user, string pass, bool isHttp)
        {
            _pendingSaveHost = host;
            _pendingSaveUser = user;
            _pendingSavePass = pass;
            _pendingSaveIsHttp = isHttp;

            _vaultBannerContent.Children.Clear();
            _vaultBannerContent.Children.Add(UiKit.MakeIcon(Icons.Key, 13, ThemeManager.InkBrush));
            _vaultBannerContent.Children.Add(new TextBlock
            {
                Text = $"Save password for {host}?",
                FontFamily = UiKit.UiFont,
                FontSize = 12,
                Foreground = ThemeManager.InkBrush,
                Margin = new Thickness(8, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            _vaultBannerContent.Children.Add(UiKit.MakePillButton("Save", () =>
            {
                VaultStore.Save(_pendingSaveHost, _pendingSaveUser, _pendingSavePass, _pendingSaveIsHttp);
                _vaultBanner.Visibility = Visibility.Collapsed;
            }, true, 24));
            _vaultBannerContent.Children.Add(new Border { Width = 6 });
            _vaultBannerContent.Children.Add(UiKit.MakePillButton("Dismiss", () => _vaultBanner.Visibility = Visibility.Collapsed, false, 24));
            _vaultBanner.Visibility = Visibility.Visible;
            Motion.SlideFadeIn(_vaultBanner, 8, -4, Motion.FastMs);
        }

        private void ShowAutofillPrompt(string host, List<KeptCredential> accounts)
        {
            var first = accounts[0];
            _vaultBannerContent.Children.Clear();
            _vaultBannerContent.Children.Add(UiKit.MakeIcon(Icons.Key, 13, ThemeManager.SafeBrush));
            _vaultBannerContent.Children.Add(new TextBlock
            {
                Text = $"Fill {(string.IsNullOrEmpty(first.Username) ? host : first.Username)}?",
                FontFamily = UiKit.UiFont,
                FontSize = 12,
                Foreground = ThemeManager.InkBrush,
                Margin = new Thickness(8, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            _vaultBannerContent.Children.Add(UiKit.MakePillButton("Fill", async () =>
            {
                if (_manager.Settings.RequireWindowsHelloForVault &&
                    !WindowsAuth.PromptWindowsVerification(this, $"Verify your identity to fill password for {first.Host}"))
                    return;
                string pw = VaultStore.GetSecret(first.Host, first.Username);
                var tab = _manager.ActiveTab;
                if (!string.IsNullOrEmpty(pw) && tab != null && _host.TryGetView(tab.Id, out var wv) && wv.CoreWebView2 != null)
                {
                    VaultStore.MarkUsed(first.Host, first.Username);
                    await wv.CoreWebView2.ExecuteScriptAsync(
                        $"window.__siftFillCredential && window.__siftFillCredential({ShieldBlocker.ToJsString(first.Username)}, {ShieldBlocker.ToJsString(pw)});");
                }
                _vaultBanner.Visibility = Visibility.Collapsed;
            }, true, 24));
            _vaultBannerContent.Children.Add(new Border { Width = 6 });
            _vaultBannerContent.Children.Add(UiKit.MakeIconButton(Icons.Close, "Dismiss", () => _vaultBanner.Visibility = Visibility.Collapsed, 22, 10));
            _vaultBanner.Visibility = Visibility.Visible;
            Motion.SlideFadeIn(_vaultBanner, 8, -4, Motion.FastMs);
        }

        public void OpenLittlePopupWindow(string url, int w = 520, int h = 620)
        {
            var dock = new DockPanel { LastChildFill = true };
            var bar = new Grid { Height = 34, Background = ThemeManager.FrameBrush };
            var win = new Window
            {
                Title = AddressParser.Pretty(url) + " — Sift",
                Icon = UiKit.CreateAppIconSource(),
                Width = Math.Max(380, Math.Min(960, w)),
                Height = Math.Max(340, Math.Min(820, h)),
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = IsVisible ? this : null
            };
            var openBtn = UiKit.MakePillButton("Open in Main Window", () =>
            {
                _manager.NewTab(url, false, true);
                win.Close();
            }, false, 24);
            openBtn.HorizontalAlignment = HorizontalAlignment.Right;
            openBtn.Margin = new Thickness(0, 0, 8, 0);
            bar.Children.Add(openBtn);
            DockPanel.SetDock(bar, Dock.Top);
            dock.Children.Add(bar);

            var wv = new WebView2 { Source = new Uri(url) };
            dock.Children.Add(wv);
            win.Content = dock;
            win.Show();
        }

        private void PromptRenameTab(TabModel tab)
        {
            string val = SimplePrompt("Rename Tab", "Custom tab title (leave blank to reset):", tab.CustomName ?? tab.DisplayTitle);
            if (val != null) _manager.RenameTab(tab.Id, val);
        }

        private void PromptCreateSpace()
        {
            string name = SimplePrompt("New Space", "Space name:", "Work");
            if (!string.IsNullOrWhiteSpace(name))
            {
                int nextColor = (_manager.Spaces.Count % (ThemeManager.SpaceColors.Length - 1)) + 1;
                _manager.CreateSpace(name, nextColor, shareSignIns: false);
            }
        }

        private string SimplePrompt(string title, string caption, string initial)
        {
            var dlg = new Window
            {
                Title = title,
                Icon = UiKit.CreateAppIconSource(),
                Width = 360,
                Height = 160,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this,
                ResizeMode = ResizeMode.NoResize,
                Background = ThemeManager.GroundBrush
            };
            ThemeManager.ApplyDwmWindowChrome(dlg);
            var tb = new TextBox
            {
                Text = initial ?? "",
                Margin = new Thickness(0, 8, 0, 12),
                Padding = new Thickness(6, 4, 6, 4),
                FontFamily = UiKit.UiFont,
                FontSize = 13
            };
            string result = null;
            var ok = new Button { Content = "OK", Width = 74, IsDefault = true, Margin = new Thickness(0, 0, 8, 0) };
            var cancel = new Button { Content = "Cancel", Width = 74, IsCancel = true };
            ok.Click += (_, __) => { result = tb.Text; dlg.DialogResult = true; };

            var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            btns.Children.Add(ok);
            btns.Children.Add(cancel);

            var panel = new StackPanel { Margin = new Thickness(16) };
            panel.Children.Add(new TextBlock { Text = caption, FontFamily = UiKit.UiFont, FontSize = 12.5, Foreground = ThemeManager.InkBrush });
            panel.Children.Add(tb);
            panel.Children.Add(btns);
            dlg.Content = panel;
            tb.SelectAll();
            tb.Focus();
            return dlg.ShowDialog() == true ? result : null;
        }
    }
}
