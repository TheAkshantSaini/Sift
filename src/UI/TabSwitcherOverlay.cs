using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Sift.Core;
using Sift.Models;

namespace Sift.UI
{
    /// <summary>
    /// Ctrl+Tab / Ctrl+Shift+Tab MRU visual tab switcher card.
    /// </summary>
    public sealed class TabSwitcherOverlay : OverlayWindow
    {
        private readonly StackPanel _listPanel;
        private readonly Border _card;
        private readonly WebPaneHost _host;
        private List<TabModel> _tabs = new List<TabModel>();
        private int _index;

        public event Action<string> TabSelected;

        public TabSwitcherOverlay(Window owner, WebPaneHost host) : base(owner)
        {
            _host = host;
            CloseOnDeactivate = false;
            _listPanel = new StackPanel { Orientation = Orientation.Vertical };
            _card = new Border
            {
                Width = 420,
                Padding = new Thickness(8),
                CornerRadius = new CornerRadius(15),
                Background = ThemeManager.GlassCardBrush,
                BorderBrush = ThemeManager.GlassBorderBrush,
                BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Child = _listPanel
            };
            Content = new Grid { Children = { _card } };

            PreviewKeyUp += (_, e) =>
            {
                if (e.Key == Key.LeftCtrl || e.Key == Key.RightCtrl)
                {
                    Commit();
                }
            };
        }

        public void Step(List<TabModel> mruTabs, bool backwards)
        {
            if (mruTabs == null || mruTabs.Count == 0) return;
            if (!IsVisible)
            {
                _tabs = mruTabs;
                _index = _tabs.Count > 1 ? (backwards ? _tabs.Count - 1 : 1) : 0;
                SyncToOwnerBounds();
                Show();
                Activate();
                Motion.ScaleFadeIn(_card, 0.96, -4, Motion.FastMs);
            }
            else
            {
                _index = (_index + (backwards ? -1 : 1) + _tabs.Count) % _tabs.Count;
            }
            Render();
        }

        public void Commit()
        {
            if (!IsVisible) return;
            Hide();
            if (_index >= 0 && _index < _tabs.Count)
            {
                TabSelected?.Invoke(_tabs[_index].Id);
            }
        }

        private void Render()
        {
            ApplyGlassCardStyle(_card, 15);
            _listPanel.Children.Clear();

            for (int i = 0; i < Math.Min(8, _tabs.Count); i++)
            {
                int idx = i;
                var tab = _tabs[i];
                bool selected = idx == _index;

                var grid = new Grid();
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                var mark = UiKit.MakeTabMark(tab, 15, _host.FaviconCache, false);
                mark.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
                mark.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Left);
                grid.Children.Add(mark);

                var stack = new StackPanel { Orientation = Orientation.Vertical };
                stack.Children.Add(new TextBlock
                {
                    Text = tab.DisplayTitle,
                    FontFamily = UiKit.UiFont,
                    FontSize = 13,
                    FontWeight = FontWeights.Medium,
                    Foreground = ThemeManager.InkBrush,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                if (!tab.IsBlank)
                {
                    stack.Children.Add(new TextBlock
                    {
                        Text = AddressParser.Pretty(tab.Url),
                        FontFamily = UiKit.UiFont,
                        FontSize = 11,
                        Foreground = ThemeManager.MutedBrush,
                        TextTrimming = TextTrimming.CharacterEllipsis
                    });
                }
                Grid.SetColumn(stack, 1);
                grid.Children.Add(stack);

                var row = new Border
                {
                    CornerRadius = new CornerRadius(9),
                    Padding = new Thickness(10, 7, 10, 7),
                    Background = selected ? ThemeManager.WashBrush : Brushes.Transparent,
                    Cursor = Cursors.Hand,
                    Child = grid
                };
                row.MouseLeftButtonUp += (_, __) => { _index = idx; Commit(); };
                _listPanel.Children.Add(row);
            }
        }
    }
}
