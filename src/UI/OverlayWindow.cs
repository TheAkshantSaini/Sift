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
            FontFamily = UiKit.UiFont;
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.Grayscale);

            if (_ownerWindow != null)
            {
                _ownerWindow.LocationChanged += (_, __) => { if (IsVisible && !CloseOnDeactivate) ClampToOwnerBounds(); };
                _ownerWindow.SizeChanged += (_, __) => { if (IsVisible && !CloseOnDeactivate) ClampToOwnerBounds(); };
            }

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

        public Rect GetOwnerLogicalBounds()
        {
            if (_ownerWindow == null) return new Rect(0, 0, 1280, 820);
            var src = PresentationSource.FromVisual(_ownerWindow);
            double sx = src?.CompositionTarget?.TransformFromDevice.M11 ?? 1.0;
            double sy = src?.CompositionTarget?.TransformFromDevice.M22 ?? 1.0;
            if (_ownerWindow.WindowState == WindowState.Maximized)
            {
                var wa = System.Windows.Forms.Screen.FromHandle(
                    new System.Windows.Interop.WindowInteropHelper(_ownerWindow).Handle).WorkingArea;
                return new Rect(wa.Left * sx, wa.Top * sy, wa.Width * sx, wa.Height * sy);
            }
            double w = _ownerWindow.ActualWidth > 0 ? _ownerWindow.ActualWidth : _ownerWindow.Width;
            double h = _ownerWindow.ActualHeight > 0 ? _ownerWindow.ActualHeight : _ownerWindow.Height;
            return new Rect(_ownerWindow.Left, _ownerWindow.Top, w, h);
        }

        public void ClampToOwnerBounds(double margin = 8)
        {
            if (_ownerWindow == null) return;
            UpdateLayout();
            Rect bounds = GetOwnerLogicalBounds();
            double w = ActualWidth > 0 ? ActualWidth : (double.IsNaN(Width) ? 300 : Width);
            double h = ActualHeight > 0 ? ActualHeight : (double.IsNaN(Height) ? 260 : Height);

            double minX = bounds.Left + margin;
            double minY = bounds.Top + margin;
            double maxX = Math.Max(minX, bounds.Right - w - margin);
            double maxY = Math.Max(minY, bounds.Bottom - h - margin);

            Left = Math.Max(minX, Math.Min(maxX, Left));
            Top = Math.Max(minY, Math.Min(maxY, Top));
        }

        public void SyncToOwnerBounds()
        {
            if (_ownerWindow == null) return;
            EnsureOwner();
            Rect bounds = GetOwnerLogicalBounds();
            Left = bounds.Left;
            Top = bounds.Top;
            Width = bounds.Width;
            Height = bounds.Height;
        }
    }
}
