using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Sift.Core;

namespace Sift.UI
{
    /// <summary>
    /// Floating Ctrl+F find bar displaying match counts ("3 of 17") over the active page.
    /// </summary>
    public sealed class FindBarOverlay : OverlayWindow
    {
        private readonly TextBox _input;
        private readonly TextBlock _countText;
        private readonly Border _card;

        public event Action<string> QueryChanged;
        public event Action<bool> FindStepRequested;
        public event Action ClosedRequested;

        public FindBarOverlay(Window owner) : base(owner)
        {
            CloseOnDeactivate = false;
            Width = 330;
            Height = 64;

            _input = new TextBox
            {
                Width = 160,
                FontFamily = UiKit.UiFont,
                FontSize = 13,
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                VerticalContentAlignment = VerticalAlignment.Center,
                Foreground = ThemeManager.InkBrush,
                CaretBrush = ThemeManager.InkBrush
            };
            _countText = new TextBlock
            {
                FontFamily = UiKit.UiFont,
                FontSize = 11.5,
                Foreground = ThemeManager.MutedBrush,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(6, 0, 6, 0)
            };

            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(_input);
            row.Children.Add(_countText);
            row.Children.Add(UiKit.MakeIconButton(Icons.Back, "Previous (Shift+Enter)", () => FindStepRequested?.Invoke(false), 24, 12));
            row.Children.Add(UiKit.MakeIconButton(Icons.Forward, "Next (Enter)", () => FindStepRequested?.Invoke(true), 24, 12));
            row.Children.Add(UiKit.MakeIconButton(Icons.Close, "Close (Esc)", CloseBar, 24, 11));

            _card = new Border
            {
                Margin = new Thickness(8),
                Padding = new Thickness(12, 6, 8, 6),
                CornerRadius = new CornerRadius(12),
                Background = ThemeManager.GlassCardBrush,
                BorderBrush = ThemeManager.GlassBorderBrush,
                BorderThickness = new Thickness(1),
                Child = row
            };
            Content = _card;

            _input.TextChanged += (_, __) => QueryChanged?.Invoke(_input.Text);
            _input.PreviewKeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter)
                {
                    e.Handled = true;
                    FindStepRequested?.Invoke(!Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
                }
                else if (e.Key == Key.Escape)
                {
                    e.Handled = true;
                    CloseBar();
                }
            };
        }

        public void ShowAtTopRight(Point screenTopRight)
        {
            ApplyGlassCardStyle(_card, 12);
            _input.Foreground = ThemeManager.InkBrush;
            _input.CaretBrush = ThemeManager.InkBrush;

            var src = PresentationSource.FromVisual(_ownerWindow);
            double sx = src?.CompositionTarget?.TransformFromDevice.M11 ?? 1.0;
            double sy = src?.CompositionTarget?.TransformFromDevice.M22 ?? 1.0;
            Left = screenTopRight.X * sx - Width - 16;
            Top = screenTopRight.Y * sy + 12;

            Show();
            Activate();
            Motion.SlideFadeIn(_card, 10, -4, Motion.FastMs);
            _input.SelectAll();
            _input.Focus();
        }

        public void UpdateCount(int activeIndex, int totalCount)
        {
            if (string.IsNullOrEmpty(_input.Text))
            {
                _countText.Text = "";
                return;
            }
            _countText.Text = totalCount == 0
                ? "0"
                : $"{Math.Max(1, activeIndex)} of {totalCount}";
        }

        public void CloseBar()
        {
            Hide();
            ClosedRequested?.Invoke();
        }
    }
}
