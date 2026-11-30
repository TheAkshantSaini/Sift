using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Sift.Core;
using Sift.Models;

namespace Sift.UI
{
    /// <summary>
    /// Reusable minimal WPF primitives matching Search's crisp monochrome craft.
    /// </summary>
    public static class UiKit
    {
        public static readonly FontFamily UiFont = new FontFamily("Segoe UI Variable Text, Segoe UI, sans-serif");
        public static readonly FontFamily DisplayFont = new FontFamily("Segoe UI Variable Display, Segoe UI Variable Text, Segoe UI, sans-serif");
        public static readonly FontFamily MonoFont = new FontFamily("Cascadia Mono, Consolas, monospace");

        public static UIElement MakeIcon(string pathData, double size, Brush stroke, double strokeThickness = 1.65)
        {
            var geom = Geometry.Parse(pathData);
            var path = new Path
            {
                Data = geom,
                Stroke = stroke,
                StrokeThickness = strokeThickness,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Stretch = Stretch.Uniform,
                Width = size,
                Height = size,
                SnapsToDevicePixels = false
            };
            return path;
        }

        public static Border MakeIconButton(string pathData, string tooltip, Action onClick, double boxSize = 26, double iconSize = 13, Brush customStroke = null, Brush hoverBackground = null, Brush hoverStroke = null)
        {
            var icon = MakeIcon(pathData, iconSize, customStroke ?? ThemeManager.MutedBrush);
            var border = new Border
            {
                Width = boxSize,
                Height = boxSize,
                CornerRadius = new CornerRadius(7),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                ToolTip = tooltip,
                Child = icon
            };
            border.MouseEnter += (_, __) =>
            {
                border.Background = hoverBackground ?? ThemeManager.HoverBrush;
                if (icon is Path p)
                {
                    if (hoverStroke != null) p.Stroke = hoverStroke;
                    else if (customStroke == null) p.Stroke = ThemeManager.InkBrush;
                }
            };
            border.MouseLeave += (_, __) =>
            {
                border.Background = Brushes.Transparent;
                if (icon is Path p) p.Stroke = customStroke ?? ThemeManager.MutedBrush;
            };
            border.MouseLeftButtonDown += (_, e) => e.Handled = true;
            border.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                onClick?.Invoke();
            };
            return border;
        }

        public static Border MakePillButton(string text, Action onClick, bool primary = false, double height = 28)
        {
            var tb = new TextBlock
            {
                Text = text,
                FontFamily = UiFont,
                FontSize = 12,
                FontWeight = FontWeights.Medium,
                Foreground = primary ? ThemeManager.GroundBrush : ThemeManager.InkBrush,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            var border = new Border
            {
                Height = height,
                Padding = new Thickness(12, 0, 12, 0),
                CornerRadius = new CornerRadius(9),
                Background = primary ? ThemeManager.InkBrush : ThemeManager.GlassWashBrush,
                BorderBrush = ThemeManager.GlassBorderBrush,
                BorderThickness = new Thickness(primary ? 0 : 1),
                Cursor = Cursors.Hand,
                Child = tb
            };
            border.MouseEnter += (_, __) => border.Opacity = 0.85;
            border.MouseLeave += (_, __) => border.Opacity = 1.0;
            border.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                onClick?.Invoke();
            };
            return border;
        }

        public static UIElement MakeTabMark(TabModel tab, double size, Dictionary<string, BitmapSource> faviconCache, bool forceLetters)
        {
            if (!forceLetters && !string.IsNullOrEmpty(tab.FaviconDataUri) && faviconCache != null && faviconCache.TryGetValue(tab.Id, out var bmp))
            {
                return new Border
                {
                    Width = size,
                    Height = size,
                    CornerRadius = new CornerRadius(3.5),
                    ClipToBounds = true,
                    Child = new Image
                    {
                        Source = bmp,
                        Width = size,
                        Height = size,
                        Stretch = Stretch.UniformToFill
                    }
                };
            }

            if (tab.IsBlank)
            {
                return MakeIcon(tab.IsPrivate ? Icons.EyeOff : Icons.Globe, size - 1, ThemeManager.MutedBrush, 1.5);
            }

            string letter = ExtractMarkLetter(tab);
            return new Border
            {
                Width = size,
                Height = size,
                CornerRadius = new CornerRadius(4),
                Background = ThemeManager.TileBrush,
                Child = new TextBlock
                {
                    Text = letter,
                    FontFamily = UiFont,
                    FontSize = Math.Max(9, size * 0.62),
                    FontWeight = FontWeights.SemiBold,
                    Foreground = ThemeManager.InkBrush,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
        }

        public static string ExtractMarkLetter(TabModel tab)
        {
            if (!string.IsNullOrWhiteSpace(tab.PinGlyph)) return tab.PinGlyph;
            return tab.GetMarkLetter(AddressParser.Pretty(tab.Url));
        }

        /// <summary>
        /// Clean original geometric vector logomark for Sift (rounded capsule with inner lens prism).
        /// </summary>
        public static UIElement MakeSiftLogo(double height, Brush brush)
        {
            var grid = new Grid
            {
                Width = height * 2.1,
                Height = height
            };
            var outer = new Border
            {
                CornerRadius = new CornerRadius(height / 2.0),
                BorderBrush = brush,
                BorderThickness = new Thickness(Math.Max(2, height * 0.11)),
                Background = Brushes.Transparent
            };
            var innerDot = new Ellipse
            {
                Width = height * 0.34,
                Height = height * 0.34,
                Fill = brush,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(height * 0.30, 0, 0, 0)
            };
            var bar = new Border
            {
                Width = height * 0.56,
                Height = Math.Max(2, height * 0.11),
                CornerRadius = new CornerRadius(height * 0.055),
                Background = brush,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, height * 0.28, 0)
            };
            grid.Children.Add(outer);
            grid.Children.Add(innerDot);
            grid.Children.Add(bar);
            return grid;
        }

        public static TextBox MakeInputBox(string placeholderHint, double width = 180)
        {
            return new TextBox
            {
                Width = width,
                Height = 28,
                Margin = new Thickness(0, 0, 6, 4),
                Padding = new Thickness(8, 4, 8, 4),
                FontFamily = UiFont,
                FontSize = 12,
                Foreground = ThemeManager.InkBrush,
                CaretBrush = ThemeManager.InkBrush,
                Background = ThemeManager.GlassWashBrush,
                BorderBrush = ThemeManager.GlassBorderBrush,
                BorderThickness = new Thickness(1),
                VerticalContentAlignment = VerticalAlignment.Center,
                ToolTip = placeholderHint
            };
        }

        private static ImageSource _cachedAppIcon;

        public static ImageSource CreateAppIconSource()
        {
            if (_cachedAppIcon != null) return _cachedAppIcon;

            const int size = 128;
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                var bgBrush = new LinearGradientBrush(
                    Color.FromRgb(16, 24, 42),
                    Color.FromRgb(28, 41, 68),
                    new Point(0, 0),
                    new Point(1, 1));
                var borderPen = new Pen(new SolidColorBrush(Color.FromArgb(80, 255, 255, 255)), 2.5);
                var outerRect = new Rect(6, 6, size - 12, size - 12);
                dc.DrawRoundedRectangle(bgBrush, borderPen, outerRect, 28, 28);

                var sheenGeo = new StreamGeometry();
                using (var ctx = sheenGeo.Open())
                {
                    ctx.BeginFigure(new Point(22, size - 6), true, true);
                    ctx.LineTo(new Point(size - 6, 36), true, false);
                    ctx.LineTo(new Point(size - 6, size - 6), true, false);
                }
                sheenGeo.Freeze();
                dc.PushClip(new RectangleGeometry(outerRect, 28, 28));
                dc.DrawGeometry(new SolidColorBrush(Color.FromArgb(24, 79, 163, 255)), null, sheenGeo);
                dc.Pop();

                var iceBrush = new SolidColorBrush(Color.FromRgb(238, 243, 252));
                var accentBrush = new SolidColorBrush(Color.FromRgb(79, 163, 255));
                var pillPen = new Pen(iceBrush, 8.5);
                dc.DrawRoundedRectangle(null, pillPen, new Rect(26, 42, 76, 44), 22, 22);
                dc.DrawEllipse(accentBrush, null, new Point(49, 64), 9.5, 9.5);
                dc.DrawRoundedRectangle(iceBrush, null, new Rect(65, 59, 25, 10), 5, 5);
            }

            var bmp = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(visual);
            bmp.Freeze();
            _cachedAppIcon = bmp;
            return _cachedAppIcon;
        }
    }
}
