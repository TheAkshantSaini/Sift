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
    /// Theme-aware popup menu opened from the topbar Addons button.
    /// Lists working Addons (no checkmarks/ticks — clicking opens that addon's themed tool box)
    /// followed by Upcoming Addons.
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
            Width = 264;
            SizeToContent = SizeToContent.Height;

            _body = new StackPanel { Orientation = Orientation.Vertical };
            _card = new Border
            {
                Margin = new Thickness(10),
                Padding = new Thickness(8),
                CornerRadius = new CornerRadius(14),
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
            Left = Math.Max(8, pt.X * sx - Width + 10);
            Top = Math.Max(8, pt.Y * sy - 6);
            Show();
            Activate();
            Motion.SlideFadeIn(_card, 0, -6, Motion.FastMs);
        }

        private void Rebuild()
        {
            ApplyGlassCardStyle(_card, 14);
            _body.Children.Clear();

            var hdr = new DockPanel { Margin = new Thickness(6, 4, 6, 6) };
            var title = new TextBlock
            {
                Text = "Addons",
                FontFamily = UiKit.UiFont,
                FontSize = 13,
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
                FontSize = 11,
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
                Margin = new Thickness(6, 7, 6, 7)
            });

            _body.Children.Add(new TextBlock
            {
                Text = "Upcoming Addons",
                FontFamily = UiKit.UiFont,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = ThemeManager.MutedBrush,
                Margin = new Thickness(8, 0, 8, 4)
            });

            foreach (var up in ExtensionsHub.UpcomingAddons)
            {
                _body.Children.Add(MakeUpcomingRow(up));
            }
        }

        private Border MakeWorkingRow(ExtensionsHub.ExtensionDef addon)
        {
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            grid.Children.Add(new TextBlock
            {
                Text = addon.Icon,
                FontSize = 13.5,
                VerticalAlignment = VerticalAlignment.Center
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
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(8, 7, 8, 7),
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
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            grid.Children.Add(new TextBlock
            {
                Text = addon.Icon,
                FontSize = 12.5,
                Opacity = 0.6,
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
                Padding = new Thickness(5, 1, 5, 1),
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
    /// Theme-aware floating box opened when clicking Page Display, Image Lens & OCR,
    /// or PiP Suite in Addons. Stays synced with Sift's Light/Dark frosted glass theme.
    /// </summary>
    public sealed class AddonToolWindow : OverlayWindow
    {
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
            Width = 304;
            SizeToContent = SizeToContent.Height;

            var layout = new DockPanel { LastChildFill = true };

            var header = new Grid { Margin = new Thickness(0, 0, 0, 10), Background = Brushes.Transparent, Cursor = Cursors.SizeAll };
            header.MouseLeftButtonDown += (_, e) =>
            {
                if (e.ButtonState == MouseButtonState.Pressed)
                {
                    try { DragMove(); } catch { }
                }
            };

            var titleStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _iconText = new TextBlock { FontSize = 14, Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
            _titleText = new TextBlock
            {
                FontFamily = UiKit.UiFont,
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = ThemeManager.InkBrush,
                VerticalAlignment = VerticalAlignment.Center
            };
            titleStack.Children.Add(_iconText);
            titleStack.Children.Add(_titleText);
            header.Children.Add(titleStack);

            var closeBtn = UiKit.MakeIconButton(Icons.Close, "Close (Esc)", () => Hide(), 24, 10);
            closeBtn.HorizontalAlignment = HorizontalAlignment.Right;
            header.Children.Add(closeBtn);
            DockPanel.SetDock(header, Dock.Top);
            layout.Children.Add(header);

            _body = new StackPanel { Orientation = Orientation.Vertical };
            layout.Children.Add(_body);

            _card = new Border
            {
                Margin = new Thickness(10),
                Padding = new Thickness(14),
                CornerRadius = new CornerRadius(14),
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
                double ownerRight = _ownerWindow.Left + _ownerWindow.Width;
                double ownerTop = _ownerWindow.Top;
                Left = Math.Max(12, ownerRight - Width - 18);
                Top = Math.Max(12, ownerTop + 56);
            }

            RebuildBody();
            Show();
            Activate();
            Motion.SlideFadeIn(_card, 0, -6, Motion.FastMs);
        }

        public void RefreshTheme()
        {
            if (string.IsNullOrEmpty(_activeAddonId)) return;
            ApplyGlassCardStyle(_card, 14);
            _titleText.Foreground = ThemeManager.InkBrush;
            if (IsVisible) RebuildBody();
        }

        private void RebuildBody()
        {
            ApplyGlassCardStyle(_card, 14);
            _titleText.Foreground = ThemeManager.InkBrush;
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

        private void BuildPageDisplayBox()
        {
            var s = _manager.Settings;

            AddDisplaySlider("Brightness", s.DisplayBrightness, 20, 180, val =>
            {
                s.DisplayBrightness = val;
                _manager.SaveSettings();
                DisplaySettingsChanged?.Invoke();
            });
            AddDisplaySlider("Contrast", s.DisplayContrast, 50, 200, val =>
            {
                s.DisplayContrast = val;
                _manager.SaveSettings();
                DisplaySettingsChanged?.Invoke();
            });
            AddDisplaySlider("Saturation", s.DisplaySaturation, 0, 200, val =>
            {
                s.DisplaySaturation = val;
                _manager.SaveSettings();
                DisplaySettingsChanged?.Invoke();
            });

            _body.Children.Add(MakeThemedCheckboxRow("Dark Reader (invert bright pages)", s.DisplayDarkReader, on =>
            {
                s.DisplayDarkReader = on;
                _manager.SaveSettings();
                DisplaySettingsChanged?.Invoke();
            }));

            var resetBtn = UiKit.MakePillButton("Reset to Defaults", () =>
            {
                s.DisplayBrightness = 100;
                s.DisplayContrast = 100;
                s.DisplaySaturation = 100;
                s.DisplayDarkReader = false;
                _manager.SaveSettings();
                DisplaySettingsChanged?.Invoke();
                RebuildBody();
            }, false, 28);
            resetBtn.Margin = new Thickness(0, 8, 0, 0);
            resetBtn.HorizontalAlignment = HorizontalAlignment.Stretch;
            _body.Children.Add(resetBtn);
        }

        private void AddDisplaySlider(string label, int initial, int min, int max, Action<int> onChange)
        {
            var wrap = new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(0, 0, 0, 8) };
            var top = new DockPanel();
            var lbl = new TextBlock
            {
                Text = label,
                FontFamily = UiKit.UiFont,
                FontSize = 12,
                Foreground = ThemeManager.InkBrush
            };
            var valLbl = new TextBlock
            {
                Text = initial + "%",
                FontFamily = UiKit.UiFont,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = ThemeManager.MutedBrush,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            DockPanel.SetDock(lbl, Dock.Left);
            top.Children.Add(lbl);
            top.Children.Add(valLbl);
            wrap.Children.Add(top);

            var slider = new Slider
            {
                Minimum = min,
                Maximum = max,
                Value = Math.Max(min, Math.Min(max, initial)),
                TickFrequency = 5,
                IsSnapToTickEnabled = true,
                Margin = new Thickness(0, 3, 0, 0)
            };
            slider.ValueChanged += (_, e) =>
            {
                int v = (int)Math.Round(e.NewValue);
                valLbl.Text = v + "%";
                onChange(v);
            };
            wrap.Children.Add(slider);
            _body.Children.Add(wrap);
        }

        private void BuildImageLensBox()
        {
            _body.Children.Add(new TextBlock
            {
                Text = "Select any page region to extract text, or pick an image to search with Google Lens.",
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

            var ocrBtn = UiKit.MakePillButton("OCR Region", () => OcrRegionRequested?.Invoke(), true, 30);
            var pickBtn = UiKit.MakePillButton("Pick Image → Lens", () => PickImageLensRequested?.Invoke(), false, 30);
            Grid.SetColumn(ocrBtn, 0);
            Grid.SetColumn(pickBtn, 2);
            row.Children.Add(ocrBtn);
            row.Children.Add(pickBtn);
            _body.Children.Add(row);

            _body.Children.Add(new TextBlock
            {
                Text = "Shortcut: Alt + Right-Click any image for Google Lens.",
                FontFamily = UiKit.UiFont,
                FontSize = 11,
                Foreground = ThemeManager.MutedBrush,
                Margin = new Thickness(0, 10, 0, 0)
            });
        }

        private void BuildPipSuiteBox()
        {
            var s = _manager.Settings;

            // 1. PiP primary action button
            var pipBtn = UiKit.MakePillButton("PiP (Float / Exit Video)", () =>
            {
                PipActionRequested?.Invoke(true, _pipRotationDeg, _pipSpeed);
            }, true, 32);
            pipBtn.HorizontalAlignment = HorizontalAlignment.Stretch;
            pipBtn.Margin = new Thickness(0, 0, 0, 8);
            _body.Children.Add(pipBtn);

            // 2. Auto PiP checkbox
            _body.Children.Add(MakeThemedCheckboxRow("Auto PiP (float when switching tabs)", s.AutoFloatVideoOnLeave, on =>
            {
                s.AutoFloatVideoOnLeave = on;
                _manager.SaveSettings();
            }));

            _body.Children.Add(new Border
            {
                Height = 1,
                Background = ThemeManager.HairlineBrush,
                Margin = new Thickness(0, 8, 0, 8)
            });

            // 3. Rotate video in steps of 90 degrees
            var rotRow = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 0, 0, 10) };
            var rotLabel = new TextBlock
            {
                Text = $"Rotate Video ({_pipRotationDeg}°)",
                FontFamily = UiKit.UiFont,
                FontSize = 12,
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
            _body.Children.Add(rotRow);

            // 4. Playback speed slider (works live while in PiP)
            var spdTop = new DockPanel();
            var spdLabel = new TextBlock
            {
                Text = "Speed",
                FontFamily = UiKit.UiFont,
                FontSize = 12,
                Foreground = ThemeManager.InkBrush,
                VerticalAlignment = VerticalAlignment.Center
            };
            var spdRight = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var spdVal = new TextBlock
            {
                Text = _pipSpeed.ToString("0.00") + "x",
                FontFamily = UiKit.UiFont,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = ThemeManager.MutedBrush,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            };
            Slider spdSlider = null;
            var spdReset = UiKit.MakePillButton("1x", () =>
            {
                _pipSpeed = 1.0;
                if (spdSlider != null) spdSlider.Value = 1.0;
                spdVal.Text = "1.00x";
                PipActionRequested?.Invoke(false, _pipRotationDeg, _pipSpeed);
            }, false, 22);
            spdRight.Children.Add(spdVal);
            spdRight.Children.Add(spdReset);
            DockPanel.SetDock(spdLabel, Dock.Left);
            DockPanel.SetDock(spdRight, Dock.Right);
            spdTop.Children.Add(spdLabel);
            spdTop.Children.Add(spdRight);
            _body.Children.Add(spdTop);

            spdSlider = new Slider
            {
                Minimum = 0.25,
                Maximum = 3.0,
                Value = _pipSpeed,
                TickFrequency = 0.25,
                IsSnapToTickEnabled = true,
                Margin = new Thickness(0, 4, 0, 0)
            };
            spdSlider.ValueChanged += (_, e) =>
            {
                _pipSpeed = Math.Round(e.NewValue * 4.0) / 4.0;
                spdVal.Text = _pipSpeed.ToString("0.00") + "x";
                PipActionRequested?.Invoke(false, _pipRotationDeg, _pipSpeed);
            };
            _body.Children.Add(spdSlider);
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
                Padding = new Thickness(6, 6, 6, 6),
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
