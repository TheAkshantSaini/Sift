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

        public static Border MakeIconButton(string pathData, string tooltip, Action onClick, double boxSize = 26, double iconSize = 13, Brush customStroke = null)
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
                border.Background = ThemeManager.HoverBrush;
                if (icon is Path p && customStroke == null) p.Stroke = ThemeManager.InkBrush;
            };
            border.MouseLeave += (_, __) =>
            {
                border.Background = Brushes.Transparent;
                if (icon is Path p && customStroke == null) p.Stroke = ThemeManager.MutedBrush;
            };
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
    }
}
