using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Sift.Core;
using Sift.Models;

namespace Sift.UI
{
    /// <summary>
    /// Shared command/address field widget used both on blank New Tabs and in the Ctrl+L / Ctrl+K overlay.
    /// Never sends keystrokes anywhere until Enter is pressed.
    /// </summary>
    public sealed class OmniboxFieldControl : Grid
    {
        private readonly BrowserManager _manager;
        private readonly WebPaneHost _host;
        private readonly TextBox _input;
        private readonly Border _chipBorder;
        private readonly TextBlock _chipText;
        private readonly StackPanel _listPanel;
        private readonly Border _listBorder;
        private readonly Border _fieldBorder;

        private readonly TextBlock _placeholder;
        private List<SuggestionItem> _offers = new List<SuggestionItem>();
        private int _selectedIndex = -1;
        private SiteSearchShortcut _lockedSite;
        private bool _tabsOnly;
        private bool _suppressTextChange;
        private CancellationTokenSource _suggestCts;

        public event Action<string> NavigateRequested;
        public event Action<string> SwitchTabRequested;
        public event Action<string> CommandRequested;
        public event Action DismissRequested;

        public OmniboxFieldControl(BrowserManager manager, WebPaneHost host)
        {
            _manager = manager;
            _host = host;

            Width = Metrics.FieldWidth;
            HorizontalAlignment = HorizontalAlignment.Center;
            VerticalAlignment = VerticalAlignment.Top;

            var stack = new StackPanel { Orientation = Orientation.Vertical };

            _chipText = new TextBlock
            {
                FontFamily = UiKit.UiFont,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = ThemeManager.AccentBrush,
                VerticalAlignment = VerticalAlignment.Center
            };
            _chipBorder = new Border
            {
                Visibility = Visibility.Collapsed,
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 3, 8, 3),
                Margin = new Thickness(0, 0, 8, 0),
                Background = ThemeManager.Frozen(Color.FromArgb(26, 59, 130, 246)),
                VerticalAlignment = VerticalAlignment.Center,
                Child = _chipText
            };

            _input = new TextBox
            {
                FontFamily = UiKit.UiFont,
                FontSize = 15,
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                VerticalContentAlignment = VerticalAlignment.Center,
                CaretBrush = ThemeManager.InkBrush,
                Foreground = ThemeManager.InkBrush
            };

            _placeholder = new TextBlock
            {
                Text = "Search or enter address",
                FontFamily = UiKit.UiFont,
                FontSize = 15,
                Foreground = ThemeManager.MutedBrush,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };

            var inputGrid = new Grid();
            inputGrid.Children.Add(_placeholder);
            inputGrid.Children.Add(_input);

            var fieldRow = new DockPanel { LastChildFill = true };
            DockPanel.SetDock(_chipBorder, Dock.Left);
            fieldRow.Children.Add(_chipBorder);
            fieldRow.Children.Add(inputGrid);

            _fieldBorder = new Border
            {
                Height = 52,
                CornerRadius = new CornerRadius(15),
                Padding = new Thickness(20, 0, 20, 0),
                Background = ThemeManager.GlassCardBrush,
                BorderBrush = ThemeManager.GlassBorderBrush,
                BorderThickness = new Thickness(1.2),
                Child = fieldRow
            };

            _listPanel = new StackPanel { Orientation = Orientation.Vertical };
            _listBorder = new Border
            {
                Margin = new Thickness(0, 8, 0, 0),
                Padding = new Thickness(6),
                CornerRadius = new CornerRadius(14),
                Background = ThemeManager.GlassCardBrush,
                BorderBrush = ThemeManager.GlassBorderBrush,
                BorderThickness = new Thickness(1),
                Visibility = Visibility.Collapsed,
                Child = _listPanel
            };

            stack.Children.Add(_fieldBorder);
            stack.Children.Add(_listBorder);
            Children.Add(stack);

            _input.TextChanged += (_, __) =>
            {
                _placeholder.Visibility = string.IsNullOrEmpty(_input.Text) && _lockedSite == null
                    ? Visibility.Visible
                    : Visibility.Collapsed;

                if (_suppressTextChange) return;
                TryLockSiteShortcut();
                RefreshSuggestions();
            };

            _input.PreviewKeyDown += OnInputKeyDown;
            ApplyTheme();
        }

        public void ApplyTheme()
        {
            _fieldBorder.Background = ThemeManager.GlassCardBrush;
            _fieldBorder.BorderBrush = ThemeManager.GlassBorderBrush;
            _listBorder.Background = ThemeManager.GlassCardBrush;
            _listBorder.BorderBrush = ThemeManager.GlassBorderBrush;
            _input.Foreground = ThemeManager.InkBrush;
            _input.CaretBrush = ThemeManager.InkBrush;
            _placeholder.Foreground = ThemeManager.MutedBrush;
            RenderSuggestions();
        }

        public void Prepare(string initialText, bool tabsOnly)
        {
            _tabsOnly = tabsOnly;
            _lockedSite = null;
            _chipBorder.Visibility = Visibility.Collapsed;
            _suppressTextChange = true;
            _input.Text = initialText ?? "";
            _suppressTextChange = false;
            RefreshSuggestions();
            _input.SelectAll();
            Dispatcher.BeginInvoke(new Action(() =>
            {
                _input.Focus();
                Keyboard.Focus(_input);
            }), System.Windows.Threading.DispatcherPriority.Input);
        }

        private void TryLockSiteShortcut()
        {
            if (_tabsOnly || _lockedSite != null) return;
            string txt = _input.Text;
            if (!txt.EndsWith(" ")) return;
            string kw = txt.Trim();
            if (string.IsNullOrEmpty(kw)) return;
            var match = _manager.Settings.SiteShortcuts?.FirstOrDefault(s =>
                string.Equals(s.Keyword, kw, StringComparison.OrdinalIgnoreCase));
            if (match != null)
            {
                _lockedSite = match;
                _chipText.Text = "Search " + match.Name;
                _chipBorder.Visibility = Visibility.Visible;
                _suppressTextChange = true;
                _input.Text = "";
                _suppressTextChange = false;
            }
        }

        private void OnInputKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Back && string.IsNullOrEmpty(_input.Text) && _lockedSite != null)
            {
                e.Handled = true;
                _lockedSite = null;
                _chipBorder.Visibility = Visibility.Collapsed;
                RefreshSuggestions();
                return;
            }
            if (e.Key == Key.Down)
            {
                e.Handled = true;
                if (_offers.Count > 0)
                {
                    _selectedIndex = (_selectedIndex + 1) % _offers.Count;
                    RenderSuggestions();
                }
                return;
            }
            if (e.Key == Key.Up)
            {
                e.Handled = true;
                if (_offers.Count > 0)
                {
                    _selectedIndex = _selectedIndex <= 0 ? _offers.Count - 1 : _selectedIndex - 1;
                    RenderSuggestions();
                }
                return;
            }
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                CommitInput();
                return;
            }
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                DismissRequested?.Invoke();
            }
        }

        private void RefreshSuggestions()
        {
            if (_suggestCts != null)
            {
                _suggestCts.Cancel();
                _suggestCts.Dispose();
                _suggestCts = null;
            }

            if (_lockedSite != null)
            {
                _offers = new List<SuggestionItem>();
                if (!string.IsNullOrWhiteSpace(_input.Text))
                {
                    _offers.Add(new SuggestionItem
                    {
                        Kind = "search",
                        Title = _input.Text.Trim(),
                        Subtitle = "Search " + _lockedSite.Name,
                        Url = SearchEngines.BuildSearchUrl(_input.Text.Trim(), _lockedSite.Template)
                    });
                }
                _selectedIndex = _offers.Count > 0 ? 0 : -1;
            }
            else
            {
                _offers = _manager.BuildSuggestions(_input.Text, _tabsOnly);
                _selectedIndex = _offers.Count > 0 ? 0 : -1;
                string raw = (_input.Text ?? "").Trim();
                if (_manager.Settings.SearchSuggestionsEnabled && !_tabsOnly && raw.Length >= 2 && !raw.StartsWith(">"))
                {
                    var cts = new CancellationTokenSource();
                    _suggestCts = cts;
                    _ = LoadRemoteSuggestionsAsync(raw, cts.Token);
                }
            }
            RenderSuggestions();
        }

        private async Task LoadRemoteSuggestionsAsync(string query, CancellationToken ct)
        {
            try
            {
                await Task.Delay(180, ct).ConfigureAwait(false);
                var items = await SearchEngines.FetchSuggestionsAsync(query, _manager.Settings, ct).ConfigureAwait(false);
                if (ct.IsCancellationRequested || items.Count == 0) return;

                await Dispatcher.InvokeAsync(() =>
                {
                    if (ct.IsCancellationRequested || _tabsOnly || _lockedSite != null) return;
                    if (!string.Equals((_input.Text ?? "").Trim(), query, StringComparison.Ordinal)) return;

                    string tpl = SearchEngines.GetTemplate(_manager.Settings.SearchEngine, _manager.Settings.CustomSearchTemplate);
                    string engineName = SearchEngines.GetTitle(_manager.Settings.SearchEngine);
                    bool changed = false;

                    foreach (var s in items)
                    {
                        if (_offers.Any(o => string.Equals(o.Title, s, StringComparison.OrdinalIgnoreCase))) continue;
                        string url = SearchEngines.BuildSearchUrl(s, tpl);
                        if (string.IsNullOrEmpty(url)) continue;
                        _offers.Add(new SuggestionItem
                        {
                            Kind = "search",
                            Title = s,
                            Subtitle = engineName + " suggestion",
                            Url = url
                        });
                        changed = true;
                        if (_offers.Count >= 10) break;
                    }

                    if (changed) RenderSuggestions();
                });
            }
            catch
            {
            }
        }

        private void RenderSuggestions()
        {
            _listPanel.Children.Clear();
            if (_offers.Count == 0)
            {
                _listBorder.Visibility = Visibility.Collapsed;
                return;
            }
            bool wasHidden = _listBorder.Visibility != Visibility.Visible;
            _listBorder.Visibility = Visibility.Visible;
            if (wasHidden) Motion.SlideFadeIn(_listBorder, 0, -4, Motion.FastMs);

            for (int i = 0; i < _offers.Count; i++)
            {
                int idx = i;
                var offer = _offers[i];
                bool selected = idx == _selectedIndex;

                var rowGrid = new Grid { Margin = new Thickness(0, 1, 0, 1) };
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                string iconPath = offer.Kind switch
                {
                    "tab" => Icons.Layers,
                    "bookmark" => Icons.Bookmark,
                    "history" => Icons.History,
                    "command" => Icons.Code,
                    "host" => Icons.Globe,
                    _ => Icons.Search
                };
                var icon = UiKit.MakeIcon(iconPath, 13, selected ? ThemeManager.InkBrush : ThemeManager.MutedBrush);
                icon.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
                icon.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Left);
                rowGrid.Children.Add(icon);

                var titleTb = new TextBlock
                {
                    Text = offer.Title,
                    FontFamily = UiKit.UiFont,
                    FontSize = 13,
                    FontWeight = FontWeights.Medium,
                    Foreground = ThemeManager.InkBrush,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(titleTb, 1);
                rowGrid.Children.Add(titleTb);

                var subTb = new TextBlock
                {
                    Text = offer.Subtitle,
                    FontFamily = UiKit.UiFont,
                    FontSize = 11.5,
                    Foreground = ThemeManager.MutedBrush,
                    Margin = new Thickness(12, 0, 0, 0),
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    MaxWidth = 220,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(subTb, 2);
                rowGrid.Children.Add(subTb);

                var rowBorder = new Border
                {
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(10, 7, 10, 7),
                    Background = selected ? ThemeManager.WashBrush : Brushes.Transparent,
                    Cursor = Cursors.Hand,
                    Child = rowGrid
                };
                rowBorder.MouseEnter += (_, __) =>
                {
                    if (_selectedIndex != idx) rowBorder.Background = ThemeManager.HoverBrush;
                };
                rowBorder.MouseLeave += (_, __) =>
                {
                    rowBorder.Background = _selectedIndex == idx ? ThemeManager.WashBrush : Brushes.Transparent;
                };
                rowBorder.MouseLeftButtonUp += (_, e) =>
                {
                    e.Handled = true;
                    ActivateOffer(offer);
                };
                _listPanel.Children.Add(rowBorder);
            }
        }

        private void CommitInput()
        {
            if (_selectedIndex >= 0 && _selectedIndex < _offers.Count)
            {
                ActivateOffer(_offers[_selectedIndex]);
                return;
            }
            string url = SearchEngines.ResolveNavigationUrl(_input.Text, _manager.Settings, _lockedSite);
            if (!string.IsNullOrEmpty(url))
            {
                NavigateRequested?.Invoke(url);
            }
        }

        private void ActivateOffer(SuggestionItem offer)
        {
            if (offer == null) return;
            if (offer.Kind == "tab" && !string.IsNullOrEmpty(offer.TabId))
            {
                SwitchTabRequested?.Invoke(offer.TabId);
            }
            else if (offer.Kind == "command" && !string.IsNullOrEmpty(offer.CommandId))
            {
                CommandRequested?.Invoke(offer.CommandId);
            }
            else if (!string.IsNullOrEmpty(offer.Url))
            {
                NavigateRequested?.Invoke(offer.Url);
            }
        }
    }

    /// <summary>
    /// Centered floating Ctrl+L / Ctrl+K Omnibox overlay window.
    /// </summary>
    public sealed class OmniboxOverlay : OverlayWindow
    {
        private readonly Border _backdrop;
        public OmniboxFieldControl Field { get; }

        public OmniboxOverlay(Window owner, BrowserManager manager, WebPaneHost host) : base(owner)
        {
            Field = new OmniboxFieldControl(manager, host)
            {
                Margin = new Thickness(0, 120, 0, 0)
            };

            _backdrop = new Border
            {
                Background = ThemeManager.Frozen(Color.FromArgb(185, 255, 255, 255))
            };
            _backdrop.MouseLeftButtonDown += (_, e) =>
            {
                if (e.OriginalSource == _backdrop) Hide();
            };

            var root = new Grid();
            root.Children.Add(_backdrop);
            root.Children.Add(Field);
            Content = root;

            Field.DismissRequested += () => Hide();
        }

        public void ShowOmnibox(string initialText, bool tabsOnly, bool hidePage)
        {
            SyncToOwnerBounds();
            byte alpha = hidePage ? (byte)255 : (byte)155;
            Color bg = ThemeManager.FrameColor;
            _backdrop.Background = ThemeManager.Frozen(Color.FromArgb(alpha, bg.R, bg.G, bg.B));
            Field.Margin = new Thickness(0, Math.Max(70, Height * 0.20), 0, 0);
            Field.ApplyTheme();
            Show();
            Activate();
            Motion.FadeIn(_backdrop, Motion.FastMs);
            Motion.ScaleFadeIn(Field, 0.96, -8, Motion.StandardMs);
            Field.Prepare(initialText, tabsOnly);
        }
    }
}
