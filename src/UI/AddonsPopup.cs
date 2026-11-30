using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using Sift.Core;
using Sift.Models;

namespace Sift.UI
{
    /// <summary>
    /// Theme-aware frosted glass popup menu opened from the topbar Addons button.
    /// Lists working Addons (no checkmarks/ticks — clicking opens that addon's themed box)
    /// followed by Upcoming Addons, clamped inside the browser window.
    /// </summary>
    public sealed class AddonsPopup : OverlayWindow
    {
        private readonly BrowserManager _manager;
        private readonly StackPanel _body;
        private readonly Border _card;

        public event Action<string> AddonSelected;
        public event Action OpenAddonsPanelRequested;

        public AddonsPopup(Window owner, BrowserManager manager) : base(owner)
        {
            _manager = manager;
            Width = 282;
            SizeToContent = SizeToContent.Height;

            _body = new StackPanel { Orientation = Orientation.Vertical };
            _card = new Border
            {
                Margin = new Thickness(14),
                Padding = new Thickness(10),
                CornerRadius = new CornerRadius(16),
                Background = ThemeManager.GlassCardBrush,
                BorderBrush = ThemeManager.GlassBorderBrush,
                BorderThickness = new Thickness(1),
                Child = _body
            };
            Content = _card;
        }

        public void ShowUnder(FrameworkElement anchor)
        {
            Rebuild();
            var src = PresentationSource.FromVisual(_ownerWindow);
            double sx = src?.CompositionTarget?.TransformFromDevice.M11 ?? 1.0;
            double sy = src?.CompositionTarget?.TransformFromDevice.M22 ?? 1.0;
            Point pt = anchor.PointToScreen(new Point(anchor.ActualWidth, anchor.ActualHeight + 4));
            Left = pt.X * sx - Width + 14;
            Top = pt.Y * sy - 8;
            Show();
            ClampToOwnerBounds(6);
            Activate();
            Motion.SlideFadeIn(_card, 0, -6, Motion.FastMs);
        }

        private void Rebuild()
        {
            ApplyGlassCardStyle(_card, 16);
            _card.Effect = new DropShadowEffect
            {
                Color = Colors.Black,
                BlurRadius = 22,
                ShadowDepth = 6,
                Opacity = ThemeManager.IsDark ? 0.48 : 0.16
            };
            _body.Children.Clear();

            var hdr = new DockPanel { Margin = new Thickness(6, 4, 6, 8) };
            var title = new TextBlock
            {
                Text = "Addons",
                FontFamily = UiKit.DisplayFont,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = ThemeManager.InkBrush,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(title, Dock.Left);
            hdr.Children.Add(title);

            var manageLink = new TextBlock
            {
                Text = "Open Tab →",
                FontFamily = UiKit.UiFont,
                FontSize = 11.5,
                FontWeight = FontWeights.Medium,
                Foreground = ThemeManager.AccentBrush,
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            manageLink.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                Hide();
                OpenAddonsPanelRequested?.Invoke();
            };
            hdr.Children.Add(manageLink);
            _body.Children.Add(hdr);

            foreach (var addon in ExtensionsHub.WorkingAddons)
            {
                _body.Children.Add(MakeWorkingRow(addon));
            }

            _body.Children.Add(new Border
            {
                Height = 1,
                Background = ThemeManager.HairlineBrush,
                Margin = new Thickness(6, 8, 6, 8)
            });

            _body.Children.Add(new TextBlock
            {
                Text = "Upcoming Addons",
                FontFamily = UiKit.UiFont,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = ThemeManager.MutedBrush,
                Margin = new Thickness(8, 0, 8, 5)
            });

            foreach (var up in ExtensionsHub.UpcomingAddons)
            {
                _body.Children.Add(MakeUpcomingRow(up));
            }
        }

        private Border MakeWorkingRow(ExtensionsHub.ExtensionDef addon)
        {
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            grid.Children.Add(new Border
            {
                Width = 22,
                Height = 22,
                CornerRadius = new CornerRadius(6),
                Background = ThemeManager.GlassWashBrush,
                BorderBrush = ThemeManager.GlassBorderBrush,
                BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = addon.Icon,
                    FontSize = 12,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            });

            var name = new TextBlock
            {
                Text = addon.Name,
                FontFamily = UiKit.UiFont,
                FontSize = 12.5,
                FontWeight = FontWeights.Medium,
                Foreground = ThemeManager.InkBrush,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(name, 1);
            grid.Children.Add(name);

            var chev = UiKit.MakeIcon(Icons.ChevronRight, 11, ThemeManager.MutedBrush, 1.8);
            chev.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            Grid.SetColumn(chev, 2);
            grid.Children.Add(chev);

            var row = new Border
            {
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(8, 7, 8, 7),
                Margin = new Thickness(0, 1, 0, 1),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                ToolTip = addon.Description,
                Child = grid
            };
            row.MouseEnter += (_, __) => row.Background = ThemeManager.HoverBrush;
            row.MouseLeave += (_, __) => row.Background = Brushes.Transparent;
            row.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                Hide();
                AddonSelected?.Invoke(addon.Id);
            };
            return row;
        }

        private Border MakeUpcomingRow(ExtensionsHub.ExtensionDef addon)
        {
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            grid.Children.Add(new TextBlock
            {
                Text = addon.Icon,
                FontSize = 12,
                Opacity = 0.55,
                Margin = new Thickness(3, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            });

            var name = new TextBlock
            {
                Text = addon.Name,
                FontFamily = UiKit.UiFont,
                FontSize = 12,
                Foreground = ThemeManager.MutedBrush,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(name, 1);
            grid.Children.Add(name);

            var badge = new Border
            {
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(6, 2, 6, 2),
                Background = ThemeManager.WashBrush,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = "Soon",
                    FontFamily = UiKit.UiFont,
                    FontSize = 9.5,
                    Foreground = ThemeManager.MutedBrush
                }
            };
            Grid.SetColumn(badge, 2);
            grid.Children.Add(badge);

            return new Border
            {
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(8, 5, 8, 5),
                Background = Brushes.Transparent,
                ToolTip = addon.Description,
                Child = grid
            };
        }
    }

    /// <summary>
    /// Theme-aware frosted glass floating box opened when clicking Page Display,
    /// Image Lens & OCR, or PiP Suite in Addons. Always stays clamped inside the browser window.
    /// </summary>
    public sealed class AddonToolWindow : OverlayWindow
    {
        private static readonly double[] SpeedSteps = { 0.5, 1.0, 1.5, 2.0, 2.5, 3.0, 3.5, 4.0 };

        private readonly BrowserManager _manager;
        private readonly Border _card;
        private readonly StackPanel _body;
        private readonly TextBlock _titleText;
        private readonly TextBlock _iconText;
        private string _activeAddonId;

        private int _pipRotationDeg = 0;
        private double _pipSpeed = 1.0;

        public event Action DisplaySettingsChanged;
        public event Action OcrRegionRequested;
        public event Action PickImageLensRequested;
        public event Action<bool, int, double> PipActionRequested;

        public AddonToolWindow(Window owner, BrowserManager manager) : base(owner)
        {
            _manager = manager;
            CloseOnDeactivate = false;
            Width = 342;
            SizeToContent = SizeToContent.Height;

            var layout = new DockPanel { LastChildFill = true };

            // Header split cleanly: Col 0 = drag grip, Col 1 = isolated close button
            var header = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var titleStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _iconText = new TextBlock { FontSize = 14.5, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            _titleText = new TextBlock
            {
                FontFamily = UiKit.DisplayFont,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = ThemeManager.InkBrush,
                VerticalAlignment = VerticalAlignment.Center
            };
            titleStack.Children.Add(_iconText);
            titleStack.Children.Add(_titleText);

            var dragArea = new Border
            {
                Background = Brushes.Transparent,
                Cursor = Cursors.SizeAll,
                Child = titleStack
            };
            dragArea.MouseLeftButtonDown += (_, e) =>
            {
                if (e.ButtonState == MouseButtonState.Pressed)
                {
                    e.Handled = true;
                    try { DragMove(); } catch { }
                    ClampToOwnerBounds(8);
                }
            };
            header.Children.Add(dragArea);

            var closeBtn = UiKit.MakeIconButton(Icons.Close, "Close (Esc)", () => Hide(), 26, 11);
            closeBtn.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(closeBtn, 1);
            header.Children.Add(closeBtn);

            DockPanel.SetDock(header, Dock.Top);
            layout.Children.Add(header);

            _body = new StackPanel { Orientation = Orientation.Vertical };
            layout.Children.Add(_body);

            _card = new Border
            {
                Margin = new Thickness(14),
                Padding = new Thickness(15),
                CornerRadius = new CornerRadius(16),
                Background = ThemeManager.GlassCardBrush,
                BorderBrush = ThemeManager.GlassBorderBrush,
                BorderThickness = new Thickness(1),
                Child = layout
            };
            Content = _card;
        }

        public void OpenAddon(string addonId)
        {
            var def = ExtensionsHub.FindById(addonId);
            if (def == null || def.IsUpcoming) return;
            _activeAddonId = def.Id;
            _iconText.Text = def.Icon;
            _titleText.Text = def.Name;

            if (!IsVisible && _ownerWindow != null)
            {
                Rect bounds = GetOwnerLogicalBounds();
                Left = bounds.Right - Width - 16;
                Top = bounds.Top + 56;
            }

            RebuildBody();
            Show();
            ClampToOwnerBounds(8);
            Activate();
            Motion.SlideFadeIn(_card, 0, -6, Motion.FastMs);
        }

        public void RefreshTheme()
        {
            if (string.IsNullOrEmpty(_activeAddonId)) return;
            ApplyCardChrome();
            if (IsVisible)
            {
                RebuildBody();
                ClampToOwnerBounds(8);
            }
        }

        private void ApplyCardChrome()
        {
            ApplyGlassCardStyle(_card, 16);
            _card.Effect = new DropShadowEffect
            {
                Color = Colors.Black,
                BlurRadius = 24,
                ShadowDepth = 6,
                Opacity = ThemeManager.IsDark ? 0.50 : 0.16
            };
            _titleText.Foreground = ThemeManager.InkBrush;
        }

        private void RebuildBody()
        {
            ApplyCardChrome();
            _body.Children.Clear();

            switch (_activeAddonId)
            {
                case "page-display":
                    BuildPageDisplayBox();
                    break;
                case "image-lens":
                    BuildImageLensBox();
                    break;
                case "pip-suite":
                    BuildPipSuiteBox();
                    break;
            }
        }

        private Border MakeGlassSection(UIElement child, Thickness? margin = null)
        {
            return new Border
            {
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(11),
                Margin = margin ?? new Thickness(0, 0, 0, 9),
                Background = ThemeManager.GlassWashBrush,
                BorderBrush = ThemeManager.GlassBorderBrush,
                BorderThickness = new Thickness(1),
                Child = child
            };
        }

        private void BuildPageDisplayBox()
        {
            var s = _manager.Settings;
            var slidersStack = new StackPanel { Orientation = Orientation.Vertical };

            slidersStack.Children.Add(MakeDisplaySliderRow("Brightness", s.DisplayBrightness, 20, 180, val =>
            {
                s.DisplayBrightness = val;
                _manager.SaveSettings();
                DisplaySettingsChanged?.Invoke();
            }));
            slidersStack.Children.Add(MakeDisplaySliderRow("Contrast", s.DisplayContrast, 50, 200, val =>
            {
                s.DisplayContrast = val;
                _manager.SaveSettings();
                DisplaySettingsChanged?.Invoke();
            }));
            slidersStack.Children.Add(MakeDisplaySliderRow("Saturation", s.DisplaySaturation, 0, 200, val =>
            {
                s.DisplaySaturation = val;
                _manager.SaveSettings();
                DisplaySettingsChanged?.Invoke();
            }, isLast: true));

            _body.Children.Add(MakeGlassSection(slidersStack));

            _body.Children.Add(MakeGlassSection(
                MakeThemedCheckboxRow("Dark Reader (invert bright pages)", s.DisplayDarkReader, on =>
                {
                    s.DisplayDarkReader = on;
                    _manager.SaveSettings();
                    DisplaySettingsChanged?.Invoke();
                }),
                new Thickness(0, 0, 0, 10)));

            var resetBtn = UiKit.MakePillButton("Reset to Defaults", () =>
            {
                s.DisplayBrightness = 100;
                s.DisplayContrast = 100;
                s.DisplaySaturation = 100;
                s.DisplayDarkReader = false;
                _manager.SaveSettings();
                DisplaySettingsChanged?.Invoke();
                RebuildBody();
                ClampToOwnerBounds(8);
            }, false, 30);
            resetBtn.HorizontalAlignment = HorizontalAlignment.Stretch;
            _body.Children.Add(resetBtn);
        }

        private StackPanel MakeDisplaySliderRow(string label, int initial, int min, int max, Action<int> onChange, bool isLast = false)
        {
            var wrap = new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(0, 0, 0, isLast ? 0 : 10) };
            var top = new DockPanel();
            var lbl = new TextBlock
            {
                Text = label,
                FontFamily = UiKit.UiFont,
                FontSize = 12,
                FontWeight = FontWeights.Medium,
                Foreground = ThemeManager.InkBrush,
                VerticalAlignment = VerticalAlignment.Center
            };
            var valPill = new Border
            {
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(6, 1, 6, 1),
                Background = ThemeManager.WashBrush,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            var valLbl = new TextBlock
            {
                Text = initial + "%",
                FontFamily = UiKit.MonoFont,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = ThemeManager.MutedBrush
            };
            valPill.Child = valLbl;
            DockPanel.SetDock(lbl, Dock.Left);
            top.Children.Add(lbl);
            top.Children.Add(valPill);
            wrap.Children.Add(top);

            var slider = MakeFrostedSlider(min, max, Math.Max(min, Math.Min(max, initial)), 5);
            slider.Margin = new Thickness(0, 5, 0, 0);
            slider.ValueChanged += (_, e) =>
            {
                int v = (int)Math.Round(e.NewValue);
                valLbl.Text = v + "%";
                onChange(v);
            };
            wrap.Children.Add(slider);
            return wrap;
        }

        private void BuildImageLensBox()
        {
            var inner = new StackPanel { Orientation = Orientation.Vertical };
            inner.Children.Add(new TextBlock
            {
                Text = "Select any region on the page to extract text, or click an image to run a Google Lens search.",
                FontFamily = UiKit.UiFont,
                FontSize = 11.5,
                Foreground = ThemeManager.MutedBrush,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 10)
            });

            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var ocrBtn = UiKit.MakePillButton("OCR Region", () => OcrRegionRequested?.Invoke(), true, 32);
            var pickBtn = UiKit.MakePillButton("Pick Image → Lens", () => PickImageLensRequested?.Invoke(), false, 32);
            Grid.SetColumn(ocrBtn, 0);
            Grid.SetColumn(pickBtn, 2);
            row.Children.Add(ocrBtn);
            row.Children.Add(pickBtn);
            inner.Children.Add(row);

            _body.Children.Add(MakeGlassSection(inner, new Thickness(0, 0, 0, 6)));

            _body.Children.Add(new TextBlock
            {
                Text = "Shortcut: Alt + Right-Click any image for instant Lens lookup.",
                FontFamily = UiKit.UiFont,
                FontSize = 11,
                Foreground = ThemeManager.MutedBrush,
                Margin = new Thickness(4, 2, 4, 0)
            });
        }

        private void BuildPipSuiteBox()
        {
            var s = _manager.Settings;

            // Section 1: PiP & Auto PiP
            var pipSection = new StackPanel { Orientation = Orientation.Vertical };
            var pipBtn = UiKit.MakePillButton("PiP  (Float / Exit Video)", () =>
            {
                PipActionRequested?.Invoke(true, _pipRotationDeg, _pipSpeed);
            }, true, 32);
            pipBtn.HorizontalAlignment = HorizontalAlignment.Stretch;
            pipBtn.Margin = new Thickness(0, 0, 0, 8);
            pipSection.Children.Add(pipBtn);

            pipSection.Children.Add(MakeThemedCheckboxRow("Auto PiP (float when switching tabs)", s.AutoFloatVideoOnLeave, on =>
            {
                s.AutoFloatVideoOnLeave = on;
                _manager.SaveSettings();
            }));
            _body.Children.Add(MakeGlassSection(pipSection));

            // Section 2: Rotate Video (steps of 90°)
            var rotRow = new DockPanel { LastChildFill = false };
            var rotLabel = new TextBlock
            {
                Text = $"Rotate Video ({_pipRotationDeg}°)",
                FontFamily = UiKit.UiFont,
                FontSize = 12,
                FontWeight = FontWeights.Medium,
                Foreground = ThemeManager.InkBrush,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(rotLabel, Dock.Left);
            rotRow.Children.Add(rotLabel);

            var rotBtns = new StackPanel { Orientation = Orientation.Horizontal };
            var rotBtn = UiKit.MakePillButton("+90°", () =>
            {
                _pipRotationDeg = (_pipRotationDeg + 90) % 360;
                rotLabel.Text = $"Rotate Video ({_pipRotationDeg}°)";
                PipActionRequested?.Invoke(false, _pipRotationDeg, _pipSpeed);
            }, false, 26);
            var rotReset = UiKit.MakePillButton("0°", () =>
            {
                _pipRotationDeg = 0;
                rotLabel.Text = "Rotate Video (0°)";
                PipActionRequested?.Invoke(false, _pipRotationDeg, _pipSpeed);
            }, false, 26);
            rotBtns.Children.Add(rotBtn);
            rotBtns.Children.Add(new Border { Width = 6 });
            rotBtns.Children.Add(rotReset);
            DockPanel.SetDock(rotBtns, Dock.Right);
            rotRow.Children.Add(rotBtns);
            _body.Children.Add(MakeGlassSection(rotRow));

            // Section 3: Frosted Speed Bar (0.5, 1, 1.5, 2, 2.5, 3, 3.5, 4)
            var spdStack = new StackPanel { Orientation = Orientation.Vertical };
            var spdHdr = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            var spdTitle = new TextBlock
            {
                Text = "Speed",
                FontFamily = UiKit.UiFont,
                FontSize = 12,
                FontWeight = FontWeights.Medium,
                Foreground = ThemeManager.InkBrush,
                VerticalAlignment = VerticalAlignment.Center
            };
            var spdBadgeText = new TextBlock
            {
                Text = FormatSpeed(_pipSpeed) + "x",
                FontFamily = UiKit.MonoFont,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White
            };
            var spdBadge = new Border
            {
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(8, 2, 8, 2),
                Background = ThemeManager.AccentBrush,
                HorizontalAlignment = HorizontalAlignment.Right,
                Child = spdBadgeText
            };
            DockPanel.SetDock(spdTitle, Dock.Left);
            spdHdr.Children.Add(spdTitle);
            spdHdr.Children.Add(spdBadge);
            spdStack.Children.Add(spdHdr);

            var spdSlider = MakeFrostedSlider(0.5, 4.0, _pipSpeed, 0.5);
            spdSlider.Margin = new Thickness(0, 0, 0, 8);
            spdStack.Children.Add(spdSlider);

            // Frosted segmented pill bar with discrete steps: 0.5, 1, 1.5, 2, 2.5, 3, 3.5, 4
            var pillTrack = new Border
            {
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(3),
                Background = ThemeManager.WashBrush,
                BorderBrush = ThemeManager.GlassBorderBrush,
                BorderThickness = new Thickness(1)
            };
            var pillGrid = new Grid();
            var stepBorders = new List<(double val, Border border, TextBlock label)>();
            for (int i = 0; i < SpeedSteps.Length; i++)
                pillGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            bool updatingFromSync = false;
            void RefreshSpeedVisuals(double target)
            {
                spdBadgeText.Text = FormatSpeed(target) + "x";
                foreach (var item in stepBorders)
                {
                    bool active = Math.Abs(item.val - target) < 0.01;
                    item.border.Background = active ? ThemeManager.AccentBrush : Brushes.Transparent;
                    item.label.Foreground = active ? Brushes.White : ThemeManager.MutedBrush;
                    item.label.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
                }
            }

            for (int i = 0; i < SpeedSteps.Length; i++)
            {
                double step = SpeedSteps[i];
                var lbl = new TextBlock
                {
                    Text = FormatSpeed(step),
                    FontFamily = UiKit.UiFont,
                    FontSize = 11,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                var cell = new Border
                {
                    Height = 24,
                    CornerRadius = new CornerRadius(6),
                    Cursor = Cursors.Hand,
                    Child = lbl
                };
                cell.MouseEnter += (_, __) =>
                {
                    if (Math.Abs(step - _pipSpeed) >= 0.01) cell.Background = ThemeManager.HoverBrush;
                };
                cell.MouseLeave += (_, __) =>
                {
                    if (Math.Abs(step - _pipSpeed) >= 0.01) cell.Background = Brushes.Transparent;
                };
                cell.MouseLeftButtonUp += (_, e) =>
                {
                    e.Handled = true;
                    _pipSpeed = step;
                    updatingFromSync = true;
                    spdSlider.Value = step;
                    updatingFromSync = false;
                    RefreshSpeedVisuals(step);
                    PipActionRequested?.Invoke(false, _pipRotationDeg, _pipSpeed);
                };
                Grid.SetColumn(cell, i);
                pillGrid.Children.Add(cell);
                stepBorders.Add((step, cell, lbl));
            }
            RefreshSpeedVisuals(_pipSpeed);

            spdSlider.ValueChanged += (_, e) =>
            {
                if (updatingFromSync) return;
                double snapped = Math.Round(e.NewValue * 2.0) / 2.0;
                snapped = Math.Max(0.5, Math.Min(4.0, snapped));
                _pipSpeed = snapped;
                RefreshSpeedVisuals(snapped);
                PipActionRequested?.Invoke(false, _pipRotationDeg, _pipSpeed);
            };

            pillTrack.Child = pillGrid;
            spdStack.Children.Add(pillTrack);
            _body.Children.Add(MakeGlassSection(spdStack, new Thickness(0)));
        }

        private static string FormatSpeed(double speed)
        {
            return Math.Abs(speed - Math.Round(speed)) < 0.01
                ? ((int)Math.Round(speed)).ToString()
                : speed.ToString("0.0");
        }

        private static string ToHexArgb(Brush brush, string fallback)
        {
            if (brush is SolidColorBrush sb)
            {
                Color c = sb.Color;
                return $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";
            }
            return fallback;
        }

        private Slider MakeFrostedSlider(double min, double max, double val, double tick)
        {
            var slider = new Slider
            {
                Minimum = min,
                Maximum = max,
                Value = val,
                TickFrequency = tick,
                IsSnapToTickEnabled = true,
                IsMoveToPointEnabled = true,
                Height = 20,
                Cursor = Cursors.Hand
            };

            string railBg = ToHexArgb(ThemeManager.WashBrush, "#24FFFFFF");
            string railBorder = ToHexArgb(ThemeManager.GlassBorderBrush, "#38FFFFFF");
            string thumbBg = ToHexArgb(ThemeManager.AccentBrush, "#3B82F6");
            string thumbRing = ToHexArgb(ThemeManager.GroundBrush, "#1C1C1E");

            string xaml = $@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
                TargetType='Slider'>
                <Grid VerticalAlignment='Center'>
                    <Border Height='5' CornerRadius='2.5' Background='{railBg}' BorderBrush='{railBorder}' BorderThickness='1' VerticalAlignment='Center'/>
                    <Track x:Name='PART_Track'>
                        <Track.DecreaseRepeatButton>
                            <RepeatButton Command='{{x:Static Slider.DecreaseLarge}}' Opacity='0' Height='18'/>
                        </Track.DecreaseRepeatButton>
                        <Track.IncreaseRepeatButton>
                            <RepeatButton Command='{{x:Static Slider.IncreaseLarge}}' Opacity='0' Height='18'/>
                        </Track.IncreaseRepeatButton>
                        <Track.Thumb>
                            <Thumb>
                                <Thumb.Template>
                                    <ControlTemplate TargetType='Thumb'>
                                        <Border Width='14' Height='14' CornerRadius='7' Background='{thumbBg}' BorderBrush='{thumbRing}' BorderThickness='2'/>
                                    </ControlTemplate>
                                </Thumb.Template>
                            </Thumb>
                        </Track.Thumb>
                    </Track>
                </Grid>
            </ControlTemplate>";

            try
            {
                slider.Template = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(xaml);
            }
            catch { }
            return slider;
        }

        private Border MakeThemedCheckboxRow(string label, bool initial, Action<bool> onChanged)
        {
            bool state = initial;
            var row = new DockPanel { LastChildFill = true };

            var box = new Border
            {
                Width = 18,
                Height = 18,
                CornerRadius = new CornerRadius(5),
                BorderThickness = new Thickness(1.5),
                BorderBrush = state ? ThemeManager.AccentBrush : ThemeManager.GlassBorderBrush,
                Background = state ? ThemeManager.AccentBrush : ThemeManager.WashBrush,
                Margin = new Thickness(0, 0, 9, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            var checkGlyph = UiKit.MakeIcon(Icons.Check, 11, Brushes.White, 2.2);
            checkGlyph.Visibility = state ? Visibility.Visible : Visibility.Collapsed;
            box.Child = checkGlyph;

            var lbl = new TextBlock
            {
                Text = label,
                FontFamily = UiKit.UiFont,
                FontSize = 12,
                Foreground = ThemeManager.InkBrush,
                VerticalAlignment = VerticalAlignment.Center
            };

            DockPanel.SetDock(box, Dock.Left);
            row.Children.Add(box);
            row.Children.Add(lbl);

            var wrap = new Border
            {
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(4, 4, 4, 4),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                Child = row
            };
            wrap.MouseEnter += (_, __) => wrap.Background = ThemeManager.HoverBrush;
            wrap.MouseLeave += (_, __) => wrap.Background = Brushes.Transparent;
            wrap.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                state = !state;
                box.BorderBrush = state ? ThemeManager.AccentBrush : ThemeManager.GlassBorderBrush;
                box.Background = state ? ThemeManager.AccentBrush : ThemeManager.WashBrush;
                checkGlyph.Visibility = state ? Visibility.Visible : Visibility.Collapsed;
                onChanged(state);
            };
            return wrap;
        }
    }
}
