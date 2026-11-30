using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Sift.Core;
using Sift.Models;

namespace Sift.UI
{
    /// <summary>
    /// Clean Site Card popover showing connection security, zoom, per-site Shield toggle,
    /// Darken This Site, Reading Mode, Hide Elements, Keep Awake, and DevTools.
    /// </summary>
    public sealed class SiteCardPopup : OverlayWindow
    {
        private readonly BrowserManager _manager;
        private readonly StackPanel _body;
        private readonly Border _card;

        public event Action<string> ActionRequested;

        public SiteCardPopup(Window owner, BrowserManager manager) : base(owner)
        {
            _manager = manager;
            Width = 310;
            SizeToContent = SizeToContent.Height;

            _body = new StackPanel { Orientation = Orientation.Vertical };
            _card = new Border
            {
                Margin = new Thickness(12),
                Padding = new Thickness(14),
                CornerRadius = new CornerRadius(14),
                Background = ThemeManager.GlassCardBrush,
                BorderBrush = ThemeManager.GlassBorderBrush,
                BorderThickness = new Thickness(1),
                Child = _body
            };
            Content = _card;
        }

        public void ShowAt(TabModel tab, Point screenTopLeft)
        {
            if (tab == null || tab.IsBlank) return;
            Rebuild(tab);

            var src = PresentationSource.FromVisual(_ownerWindow);
            double sx = src?.CompositionTarget?.TransformFromDevice.M11 ?? 1.0;
            double sy = src?.CompositionTarget?.TransformFromDevice.M22 ?? 1.0;
            Left = Math.Max(8, screenTopLeft.X * sx - 12);
            Top = Math.Max(8, screenTopLeft.Y * sy);
            Show();
            ClampToOwnerBounds(8);
            Activate();
            Motion.SlideFadeIn(_card, -6, -6, Motion.FastMs);
        }

        private void Rebuild(TabModel tab)
        {
            ApplyGlassCardStyle(_card, 14);
            _body.Children.Clear();

            var atRest = AddressParser.GetAtRest(tab.Url);
            string host = ShieldBlocker.ExtractNormalizedHost(tab.Url);

            // Header: Security badge + domain
            var secRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            bool isSecure = atRest.Kind == SiteSecurityKind.Secure;
            var lockIcon = UiKit.MakeIcon(
                isSecure ? Icons.Lock : Icons.Unlock,
                13,
                isSecure ? ThemeManager.SafeBrush : ThemeManager.UnsafeBrush);
            lockIcon.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            secRow.Children.Add(lockIcon);
            secRow.Children.Add(new TextBlock
            {
                Text = isSecure ? "Secure connection" : (atRest.Kind == SiteSecurityKind.NotSecure ? "Not secure (HTTP)" : "Local page"),
                FontFamily = UiKit.UiFont,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = isSecure ? ThemeManager.SafeBrush : ThemeManager.UnsafeBrush,
                Margin = new Thickness(6, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            _body.Children.Add(secRow);

            _body.Children.Add(new TextBlock
            {
                Text = string.IsNullOrEmpty(atRest.Name) ? tab.DisplayTitle : (atRest.Lead + atRest.Name + atRest.Tail),
                FontFamily = UiKit.UiFont,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = ThemeManager.InkBrush,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 0, 0, 10)
            });

            // Quick copy actions
            var copyRow = new UniformGridCompat();
            copyRow.Add(MakeChip("Copy Link", () => { ActionRequested?.Invoke("copy-clean"); Hide(); }));
            copyRow.Add(MakeChip("Copy Markdown", () => { ActionRequested?.Invoke("copy-md"); Hide(); }));
            _body.Children.Add(copyRow);

            AddDivider();

            // Zoom control row
            var zoomGrid = new Grid { Margin = new Thickness(0, 4, 0, 4) };
            zoomGrid.Children.Add(new TextBlock
            {
                Text = "Page Zoom",
                FontFamily = UiKit.UiFont,
                FontSize = 12.5,
                Foreground = ThemeManager.InkBrush,
                VerticalAlignment = VerticalAlignment.Center
            });
            var zoomBtns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            zoomBtns.Children.Add(MakeSmallBtn("-", () => { ActionRequested?.Invoke("zoom-out"); Rebuild(tab); }));
            zoomBtns.Children.Add(new TextBlock
            {
                Text = Math.Round(tab.ZoomFactor * 100) + "%",
                FontFamily = UiKit.UiFont,
                FontSize = 12,
                Foreground = ThemeManager.MutedBrush,
                Margin = new Thickness(8, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            zoomBtns.Children.Add(MakeSmallBtn("+", () => { ActionRequested?.Invoke("zoom-in"); Rebuild(tab); }));
            zoomGrid.Children.Add(zoomBtns);
            _body.Children.Add(zoomGrid);

            AddDivider();

            if (!string.IsNullOrEmpty(host))
            {
                bool shieldOn = ShieldBlocker.IsActiveForPage(tab.Url, _manager.Settings);
                AddToggleRow(Icons.Shield, "Block ads & trackers", shieldOn, () =>
                {
                    ActionRequested?.Invoke("toggle-shield");
                    Rebuild(tab);
                });

                bool duskOn = DuskMode.ShouldApply(tab.Url, tab.IsDuskForced, _manager.Settings, ThemeManager.IsDark);
                AddToggleRow(Icons.Moon, "Darken this site", duskOn, () =>
                {
                    ActionRequested?.Invoke("toggle-dusk");
                    Rebuild(tab);
                });
            }

            AddToggleRow(Icons.Book, "Reading mode", tab.IsReaderActive, () =>
            {
                ActionRequested?.Invoke("toggle-reader");
                Hide();
            });

            AddToggleRow(Icons.Layers, "Keep this tab awake", tab.KeepAwake, () =>
            {
                ActionRequested?.Invoke("toggle-awake");
                Rebuild(tab);
            });

            AddDivider();

            int hiddenCount = _manager.Curtain.GetRules(host).Count;
            AddActionRow(Icons.EyeOff, "Hide elements on page", () => { ActionRequested?.Invoke("hide-elements"); Hide(); });
            if (hiddenCount > 0)
            {
                AddActionRow(Icons.Trash, $"Hidden on this site ({hiddenCount})", () => { ActionRequested?.Invoke("manage-hidden"); Hide(); });
            }
            AddActionRow(Icons.Code, "Edit site style (CSS)...", () => { ActionRequested?.Invoke("edit-site-style"); Hide(); });
            AddActionRow(Icons.Globe, "Translate page", () => { ActionRequested?.Invoke("translate-page"); Hide(); });
            if (!string.IsNullOrEmpty(host))
            {
                bool alwaysTrans = _manager.Settings.AlwaysTranslateHosts != null &&
                                   _manager.Settings.AlwaysTranslateHosts.Exists(h => string.Equals(h, host, StringComparison.OrdinalIgnoreCase));
                AddToggleRow(Icons.Globe, "Always translate " + host, alwaysTrans, () =>
                {
                    ActionRequested?.Invoke("toggle-always-translate");
                    Rebuild(tab);
                });
            }
            AddActionRow(Icons.Camera, "Capture page (PNG)", () => { ActionRequested?.Invoke("capture-page"); Hide(); });
            AddActionRow(Icons.Code, "Web Inspector (DevTools)", () => { ActionRequested?.Invoke("devtools"); Hide(); });
        }

        private void AddDivider()
        {
            _body.Children.Add(new Border
            {
                Height = 1,
                Background = ThemeManager.HairlineBrush,
                Margin = new Thickness(0, 8, 0, 8)
            });
        }

        private void AddToggleRow(string iconPath, string label, bool value, Action onClick)
        {
            var row = new Grid { Cursor = Cursors.Hand };
            var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            left.Children.Add(UiKit.MakeIcon(iconPath, 13, value ? ThemeManager.InkBrush : ThemeManager.MutedBrush));
            left.Children.Add(new TextBlock
            {
                Text = label,
                FontFamily = UiKit.UiFont,
                FontSize = 12.5,
                Foreground = ThemeManager.InkBrush,
                Margin = new Thickness(8, 0, 0, 0)
            });
            row.Children.Add(left);

            var pill = new Border
            {
                Width = 30,
                Height = 16,
                CornerRadius = new CornerRadius(8),
                Background = value ? ThemeManager.SafeBrush : ThemeManager.FaintBrush,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new Border
                {
                    Width = 12,
                    Height = 12,
                    CornerRadius = new CornerRadius(6),
                    Background = ThemeManager.GroundBrush,
                    HorizontalAlignment = value ? HorizontalAlignment.Right : HorizontalAlignment.Left,
                    Margin = new Thickness(2)
                }
            };
            row.Children.Add(pill);

            var wrap = new Border
            {
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(6, 6, 6, 6),
                Background = Brushes.Transparent,
                Child = row
            };
            wrap.MouseEnter += (_, __) => wrap.Background = ThemeManager.HoverBrush;
            wrap.MouseLeave += (_, __) => wrap.Background = Brushes.Transparent;
            wrap.MouseLeftButtonUp += (_, e) => { e.Handled = true; onClick(); };
            _body.Children.Add(wrap);
        }

        private void AddActionRow(string iconPath, string label, Action onClick)
        {
            var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            left.Children.Add(UiKit.MakeIcon(iconPath, 13, ThemeManager.MutedBrush));
            left.Children.Add(new TextBlock
            {
                Text = label,
                FontFamily = UiKit.UiFont,
                FontSize = 12.5,
                Foreground = ThemeManager.InkBrush,
                Margin = new Thickness(8, 0, 0, 0)
            });
            var wrap = new Border
            {
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(6, 6, 6, 6),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                Child = left
            };
            wrap.MouseEnter += (_, __) => wrap.Background = ThemeManager.HoverBrush;
            wrap.MouseLeave += (_, __) => wrap.Background = Brushes.Transparent;
            wrap.MouseLeftButtonUp += (_, e) => { e.Handled = true; onClick(); };
            _body.Children.Add(wrap);
        }

        private Border MakeChip(string text, Action onClick)
        {
            var b = new Border
            {
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(8, 5, 8, 5),
                Background = ThemeManager.WashBrush,
                Cursor = Cursors.Hand,
                Margin = new Thickness(0, 0, 6, 0),
                Child = new TextBlock
                {
                    Text = text,
                    FontFamily = UiKit.UiFont,
                    FontSize = 11.5,
                    Foreground = ThemeManager.InkBrush,
                    HorizontalAlignment = HorizontalAlignment.Center
                }
            };
            b.MouseLeftButtonUp += (_, e) => { e.Handled = true; onClick(); };
            return b;
        }

        private Border MakeSmallBtn(string text, Action onClick)
        {
            var b = new Border
            {
                Width = 24,
                Height = 22,
                CornerRadius = new CornerRadius(6),
                Background = ThemeManager.WashBrush,
                Cursor = Cursors.Hand,
                Child = new TextBlock
                {
                    Text = text,
                    FontFamily = UiKit.UiFont,
                    FontSize = 13,
                    Foreground = ThemeManager.InkBrush,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            b.MouseLeftButtonUp += (_, e) => { e.Handled = true; onClick(); };
            return b;
        }

        private sealed class UniformGridCompat : StackPanel
        {
            public UniformGridCompat() { Orientation = Orientation.Horizontal; }
            public void Add(UIElement el) => Children.Add(el);
        }
    }
}
