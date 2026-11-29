using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Web.WebView2.Wpf;
using Sift.Core;
using Sift.Models;

namespace Sift.UI
{
    /// <summary>
    /// Floating Peek preview panel opened on modified click (Shift+Click) over any link.
    /// </summary>
    public sealed class PeekOverlay : OverlayWindow
    {
        private readonly AppSettings _settings;
        private readonly Border _card;
        private readonly TextBlock _urlLabel;
        private readonly Border _webHost;
        private WebView2 _peekWeb;
        private string _currentUrl = "";

        public event Action<string> OpenInTabRequested;

        public PeekOverlay(Window owner, AppSettings settings) : base(owner)
        {
            _settings = settings;

            var dim = new Border { Background = ThemeManager.Frozen(Color.FromArgb(115, 0, 0, 0)) };
            dim.MouseLeftButtonDown += (_, __) => ClosePeek();

            var layout = new DockPanel { LastChildFill = true };

            var header = new Grid { Height = 40, Margin = new Thickness(12, 6, 10, 6) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _urlLabel = new TextBlock
            {
                FontFamily = UiKit.UiFont,
                FontSize = 12,
                Foreground = ThemeManager.MutedBrush,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
            header.Children.Add(_urlLabel);

            var btns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            btns.Children.Add(UiKit.MakePillButton("Open in Tab", () =>
            {
                string u = _currentUrl;
                ClosePeek();
                if (!string.IsNullOrEmpty(u)) OpenInTabRequested?.Invoke(u);
            }, true, 24));
            btns.Children.Add(new Border { Width = 6 });
            btns.Children.Add(UiKit.MakeIconButton(Icons.Copy, "Copy Clean Link", () =>
            {
                if (!string.IsNullOrEmpty(_currentUrl)) Clipboard.SetText(CleanLinks.StripTracking(_currentUrl));
            }, 24, 12));
            btns.Children.Add(UiKit.MakeIconButton(Icons.Close, "Close Peek (Esc)", ClosePeek, 24, 11));
            Grid.SetColumn(btns, 1);
            header.Children.Add(btns);

            DockPanel.SetDock(header, Dock.Top);
            layout.Children.Add(header);

            _webHost = new Border
            {
                CornerRadius = new CornerRadius(0, 0, 12, 12),
                ClipToBounds = true
            };
            layout.Children.Add(_webHost);

            _card = new Border
            {
                Margin = new Thickness(64, 48, 64, 48),
                CornerRadius = new CornerRadius(16),
                Background = ThemeManager.GlassCardBrush,
                BorderBrush = ThemeManager.GlassBorderBrush,
                BorderThickness = new Thickness(1),
                Child = layout
            };

            var root = new Grid();
            root.Children.Add(dim);
            root.Children.Add(_card);
            Content = root;

            PreviewKeyDown += (_, e) =>
            {
                if (e.Key == Key.Escape) { e.Handled = true; ClosePeek(); }
            };
        }

        public async void ShowPeek(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return;
            _currentUrl = url;
            ApplyGlassCardStyle(_card, 16);
            _urlLabel.Foreground = ThemeManager.MutedBrush;
            _urlLabel.Text = AddressParser.Pretty(url);

            SyncToOwnerBounds();
            Show();
            Activate();
            Motion.ScaleFadeIn(_card, 0.96, 8, Motion.StandardMs);

            if (_peekWeb == null)
            {
                _peekWeb = new WebView2();
                _webHost.Child = _peekWeb;
                var env = await WebPaneHost.GetSharedEnvironmentAsync(_settings);
                await _peekWeb.EnsureCoreWebView2Async(env);
                _peekWeb.CoreWebView2.SourceChanged += (_, __) =>
                {
                    _currentUrl = _peekWeb.CoreWebView2.Source ?? _currentUrl;
                    _urlLabel.Text = AddressParser.Pretty(_currentUrl);
                };
            }
            _peekWeb.CoreWebView2?.Navigate(url);
        }

        public void ClosePeek()
        {
            Hide();
            if (_peekWeb?.CoreWebView2 != null)
            {
                _peekWeb.CoreWebView2.Navigate("about:blank");
            }
        }
    }
}
