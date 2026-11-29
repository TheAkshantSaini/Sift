using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Sift.Core;

namespace Sift.UI
{
    /// <summary>
    /// Airspace-free owned transparent overlay window that sits cleanly above
    /// native WebView2 HWNDs without clipping.
    /// </summary>
    public class OverlayWindow : Window
    {
        protected readonly Window _ownerWindow;
        public bool CloseOnDeactivate { get; set; } = true;

        public OverlayWindow(Window owner)
        {
            _ownerWindow = owner;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.Manual;
            UseLayoutRounding = true;
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.Grayscale);

            PreviewKeyDown += (_, e) =>
            {
                if (e.Key == Key.Escape)
                {
                    e.Handled = true;
                    Hide();
                }
            };
            Deactivated += (_, __) =>
            {
                if (CloseOnDeactivate && IsVisible) Hide();
            };
        }

        protected void EnsureOwner()
        {
            if (Owner == null && _ownerWindow != null && _ownerWindow.IsVisible)
            {
                Owner = _ownerWindow;
            }
        }

        public new void Show()
        {
            EnsureOwner();
            base.Show();
        }

        public static void ApplyGlassCardStyle(Border card, double cornerRadius = 14)
        {
            if (card == null) return;
            card.CornerRadius = new CornerRadius(cornerRadius);
            card.Background = ThemeManager.GlassCardBrush;
            card.BorderBrush = ThemeManager.GlassBorderBrush;
            card.BorderThickness = new Thickness(1);
        }

        public void SyncToOwnerBounds()
        {
            if (_ownerWindow == null) return;
            EnsureOwner();
            if (_ownerWindow.WindowState == WindowState.Maximized)
            {
                var src = PresentationSource.FromVisual(_ownerWindow);
                double sx = src?.CompositionTarget?.TransformFromDevice.M11 ?? 1.0;
                double sy = src?.CompositionTarget?.TransformFromDevice.M22 ?? 1.0;
                var wa = System.Windows.Forms.Screen.FromHandle(
                    new System.Windows.Interop.WindowInteropHelper(_ownerWindow).Handle).WorkingArea;
                Left = wa.Left * sx;
                Top = wa.Top * sy;
                Width = wa.Width * sx;
                Height = wa.Height * sy;
            }
            else
            {
                Left = _ownerWindow.Left;
                Top = _ownerWindow.Top;
                Width = _ownerWindow.Width;
                Height = _ownerWindow.Height;
            }
        }
    }
}
