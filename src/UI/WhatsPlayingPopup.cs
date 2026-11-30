using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Sift.Core;
using Sift.Models;

namespace Sift.UI
{
    /// <summary>
    /// "What's playing" popover listing every active or paused media tab across all spaces.
    /// </summary>
    public sealed class WhatsPlayingPopup : OverlayWindow
    {
        private readonly BrowserManager _manager;
        private readonly WebPaneHost _host;
        private readonly StackPanel _body;
        private readonly Border _card;

        public WhatsPlayingPopup(Window owner, BrowserManager manager, WebPaneHost host) : base(owner)
        {
            _manager = manager;
            _host = host;
            Width = 340;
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

        public void ShowAt(Point screenPt)
        {
            Rebuild();
            var src = PresentationSource.FromVisual(_ownerWindow);
            double sx = src?.CompositionTarget?.TransformFromDevice.M11 ?? 1.0;
            double sy = src?.CompositionTarget?.TransformFromDevice.M22 ?? 1.0;
            Left = Math.Max(8, screenPt.X * sx - 12);
            Top = Math.Max(8, screenPt.Y * sy - 200);
            Show();
            ClampToOwnerBounds(8);
            Activate();
            Motion.SlideFadeIn(_card, 0, 8, Motion.FastMs);
        }

        private void Rebuild()
        {
            ApplyGlassCardStyle(_card, 14);
            _body.Children.Clear();

            _body.Children.Add(new TextBlock
            {
                Text = "What's Playing",
                FontFamily = UiKit.UiFont,
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = ThemeManager.InkBrush,
                Margin = new Thickness(0, 0, 0, 8)
            });

            var mediaTabs = _manager.GetMediaTabs();
            if (mediaTabs.Count == 0)
            {
                _body.Children.Add(new TextBlock
                {
                    Text = "Nothing playing in any tab right now.",
                    FontFamily = UiKit.UiFont,
                    FontSize = 12,
                    Foreground = ThemeManager.MutedBrush
                });
                return;
            }

            foreach (var tab in mediaTabs)
            {
                var space = _manager.Spaces.FirstOrDefault(s => s.Id == tab.SpaceId);
                string domain = ShieldBlocker.ExtractNormalizedHost(tab.Url);
                string sub = $"{(string.IsNullOrEmpty(domain) ? "" : domain + " · ")}Space \"{space?.Name ?? "Personal"}\" · {(tab.IsPlayingAudio ? "Playing" : "Paused")}";

                var row = new Grid();
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var info = new StackPanel { Orientation = Orientation.Vertical, Cursor = Cursors.Hand };
                info.Children.Add(new TextBlock
                {
                    Text = tab.DisplayTitle,
                    FontFamily = UiKit.UiFont,
                    FontSize = 12.5,
                    FontWeight = FontWeights.Medium,
                    Foreground = ThemeManager.InkBrush,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                info.Children.Add(new TextBlock
                {
                    Text = sub,
                    FontFamily = UiKit.UiFont,
                    FontSize = 11,
                    Foreground = ThemeManager.MutedBrush,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                info.MouseLeftButtonUp += (_, __) => { _manager.SelectTab(tab.Id); Hide(); };
                row.Children.Add(info);

                var btns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                btns.Children.Add(UiKit.MakePillButton(tab.IsPlayingAudio ? "Pause" : "Play", () =>
                {
                    _host.ToggleMediaInTab(tab);
                    Hide();
                }, false, 24));
                btns.Children.Add(new Border { Width = 4 });
                btns.Children.Add(UiKit.MakeIconButton(tab.IsMuted ? Icons.VolumeMute : Icons.Volume,
                    tab.IsMuted ? "Unmute" : "Mute", () =>
                    {
                        _manager.ToggleMuteTab(tab.Id);
                        if (_host.TryGetView(tab.Id, out var wv) && wv.CoreWebView2 != null)
                            wv.CoreWebView2.IsMuted = tab.IsMuted;
                        Rebuild();
                    }, 24, 12));
                Grid.SetColumn(btns, 1);
                row.Children.Add(btns);

                _body.Children.Add(new Border
                {
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(8, 6, 8, 6),
                    Margin = new Thickness(0, 0, 0, 4),
                    Background = ThemeManager.HoverBrush,
                    Child = row
                });
            }
        }
    }
}
