using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;
using Sift.Models;

namespace Sift.Core
{
    public static class Metrics
    {
        public const double TopStripHeight = 46;
        public const double CompactTopStripHeight = 36;
        public const double CardGap = 8;
        public const double CardRadius = 12;
        public const double TabWidth = 186;
        public const double TabMinWidth = 36;
        public const double TabHeight = 30;
        public const double TabGap = 2;
        public const double PinSize = 34;
        public const double FieldWidth = 560;
        public const double SidebarDefault = 232;
        public const double SidebarMin = 176;
        public const double SidebarNarrowThreshold = 196;
        public const double SidebarIconStripWidth = 58;
        public const double SidebarMax = 440;
        public const double GripWidth = 4;
        public const double GripRestHeight = 28;
        public const double GripLitHeight = 40;
    }

    /// <summary>
    /// Search's exact Light/Dark palette pairs, greys, space color washes,
    /// and Windows DWM / system theme integration.
    /// </summary>
    public static class ThemeManager
    {
        public static event Action ThemeChanged;

        public static bool IsDark { get; private set; }
        private static LookMode _currentLook = LookMode.System;

        public static readonly Color[] SpaceColors =
        {
            Color.FromRgb(115, 120, 133), // None
            Color.FromRgb(66, 133, 245),  // Blue
            Color.FromRgb(51, 168, 115),  // Green
            Color.FromRgb(245, 158, 51),  // Orange
            Color.FromRgb(230, 84, 102),  // Red
            Color.FromRgb(158, 102, 230), // Violet
        };

        public static readonly string[] SpaceColorNames =
        {
            "None", "Blue", "Green", "Orange", "Red", "Violet"
        };

        static ThemeManager()
        {
            SystemEvents.UserPreferenceChanged += (_, e) =>
            {
                if (e.Category == UserPreferenceCategory.General && _currentLook == LookMode.System)
                {
                    Refresh();
                }
            };
            Refresh();
        }

        public static void SetLook(LookMode look)
        {
            _currentLook = look;
            Refresh();
        }

        public static void Refresh()
        {
            bool nextDark = _currentLook switch
            {
                LookMode.Light => false,
                LookMode.Dark => true,
                _ => ReadSystemDarkTheme()
            };
            bool changed = nextDark != IsDark;
            IsDark = nextDark;
            if (changed)
            {
                ThemeChanged?.Invoke();
            }
        }

        private static bool ReadSystemDarkTheme()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    object val = key?.GetValue("AppsUseLightTheme");
                    if (val is int i) return i == 0;
                }
            }
            catch { }
            return false;
        }

        // Exact Design.swift palette pairs
        public static Color GroundColor => IsDark ? Gray(0.11) : Gray(1.0);
        public static Color FrameColor => IsDark ? Gray(0.075) : Gray(0.955);
        public static Color InkColor => IsDark ? Gray(0.93) : Gray(0.09);
        public static Color MutedColor => IsDark ? Gray(0.58) : Gray(0.55);
        public static Color FaintColor => IsDark ? Gray(0.32) : Gray(0.83);
        public static Color HairlineColor => IsDark ? Gray(0.20) : Gray(0.91);
        public static Color WashColor => IsDark ? Gray(0.175) : Gray(0.937);
        public static Color HoverColor => IsDark ? Gray(0.15) : Gray(0.965);
        public static Color TileColor => IsDark ? Color.FromArgb(140, 45, 45, 45) : Color.FromArgb(140, 235, 235, 235);
        public static Color PinLiveColor => IsDark ? Color.FromArgb(38, 255, 255, 255) : Color.FromArgb(26, 0, 0, 0);
        public static Color SafeColor => IsDark ? Color.FromRgb(74, 222, 128) : Color.FromRgb(20, 128, 61);
        public static Color UnsafeColor => IsDark ? Color.FromRgb(250, 204, 21) : Color.FromRgb(181, 84, 10);
        public static Color DangerColor => IsDark ? Color.FromRgb(248, 113, 113) : Color.FromRgb(220, 38, 38);
        public static Color AccentColor => Color.FromRgb(59, 130, 246);

        public static SolidColorBrush GroundBrush => Frozen(GroundColor);
        public static SolidColorBrush FrameBrush => Frozen(FrameColor);
        public static SolidColorBrush InkBrush => Frozen(InkColor);
        public static SolidColorBrush MutedBrush => Frozen(MutedColor);
        public static SolidColorBrush FaintBrush => Frozen(FaintColor);
        public static SolidColorBrush HairlineBrush => Frozen(HairlineColor);
        public static SolidColorBrush WashBrush => Frozen(WashColor);
        public static SolidColorBrush HoverBrush => Frozen(HoverColor);
        public static SolidColorBrush TileBrush => Frozen(TileColor);
        public static SolidColorBrush PinLiveBrush => Frozen(PinLiveColor);
        public static SolidColorBrush SafeBrush => Frozen(SafeColor);
        public static SolidColorBrush UnsafeBrush => Frozen(UnsafeColor);
        public static SolidColorBrush DangerBrush => Frozen(DangerColor);
        public static SolidColorBrush AccentBrush => Frozen(AccentColor);

        // macOS-inspired frosted glassmorphism palette + crisp 1px hairline rims
        public static Color GlassSurfaceColor => IsDark ? Color.FromArgb(198, 22, 23, 27) : Color.FromArgb(212, 244, 246, 250);
        public static Color GlassCardColor => IsDark ? Color.FromArgb(238, 28, 29, 34) : Color.FromRgb(255, 255, 255);
        public static Color GlassBorderColor => IsDark ? Color.FromArgb(46, 255, 255, 255) : Color.FromArgb(28, 15, 23, 42);
        public static Color GlassSpecularColor => IsDark ? Color.FromArgb(32, 255, 255, 255) : Color.FromArgb(220, 255, 255, 255);
        public static Color GlassWashColor => IsDark ? Color.FromArgb(44, 255, 255, 255) : Color.FromRgb(255, 255, 255);
        public static Color GlassHoverColor => IsDark ? Color.FromArgb(24, 255, 255, 255) : Color.FromArgb(165, 255, 255, 255);

        public static SolidColorBrush GlassSurfaceBrush => Frozen(GlassSurfaceColor);
        public static SolidColorBrush GlassCardBrush => Frozen(GlassCardColor);
        public static SolidColorBrush GlassBorderBrush => Frozen(GlassBorderColor);
        public static SolidColorBrush GlassSpecularBrush => Frozen(GlassSpecularColor);
        public static SolidColorBrush GlassWashBrush => Frozen(GlassWashColor);
        public static SolidColorBrush GlassHoverBrush => Frozen(GlassHoverColor);

        /// <summary>
        /// Chrome background washed lightly with the active space's color (7% light, 11% dark),
        /// optionally translucent for macOS-inspired desktop vibrancy without ever tinting web content.
        /// </summary>
        public static Brush GetChromeBrush(bool isFrameGround, int spaceColorIndex, bool glass = false)
        {
            Color baseColor = isFrameGround ? FrameColor : GroundColor;
            Color resolved = baseColor;
            if (spaceColorIndex > 0 && spaceColorIndex < SpaceColors.Length)
            {
                Color tint = SpaceColors[spaceColorIndex];
                double mix = IsDark ? 0.11 : 0.07;
                byte r = (byte)Math.Round(baseColor.R * (1 - mix) + tint.R * mix);
                byte g = (byte)Math.Round(baseColor.G * (1 - mix) + tint.G * mix);
                byte b = (byte)Math.Round(baseColor.B * (1 - mix) + tint.B * mix);
                resolved = Color.FromRgb(r, g, b);
            }
            if (glass)
            {
                byte a = IsDark ? (byte)196 : (byte)204;
                return Frozen(Color.FromArgb(a, resolved.R, resolved.G, resolved.B));
            }
            return Frozen(resolved);
        }

        public static SolidColorBrush Frozen(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        private static Color Gray(double level)
        {
            byte v = (byte)Math.Round(level * 255.0);
            return Color.FromRgb(v, v, v);
        }

        // Win32 DWM & HWND rounded clipping helpers
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateRoundRectRgn(int left, int top, int right, int bottom, int widthEllipse, int heightEllipse);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        [DllImport("user32.dll")]
        private static extern int SetWindowRgn(IntPtr hWnd, IntPtr hRgn, bool bRedraw);

        public static void ApplyDwmWindowChrome(Window window)
        {
            if (window == null) return;
            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;

            int darkVal = IsDark ? 1 : 0;
            DwmSetWindowAttribute(hwnd, 20 /* DWMWA_USE_IMMERSIVE_DARK_MODE */, ref darkVal, sizeof(int));

            int cornerPref = 2 /* DWMWCP_ROUND */;
            DwmSetWindowAttribute(hwnd, 33 /* DWMWA_WINDOW_CORNER_PREFERENCE */, ref cornerPref, sizeof(int));
        }

        public static void ApplyRoundedHwndClip(IntPtr hwnd, int widthPx, int heightPx, int radiusPx)
        {
            if (hwnd == IntPtr.Zero || widthPx <= 0 || heightPx <= 0) return;
            if (radiusPx <= 0)
            {
                SetWindowRgn(hwnd, IntPtr.Zero, true);
                return;
            }
            IntPtr rgn = CreateRoundRectRgn(0, 0, widthPx + 1, heightPx + 1, radiusPx * 2, radiusPx * 2);
            if (rgn != IntPtr.Zero)
            {
                // OS owns rgn if SetWindowRgn succeeds (non-zero); only delete on failure
                if (SetWindowRgn(hwnd, rgn, true) == 0)
                {
                    DeleteObject(rgn);
                }
            }
        }
    }

    /// <summary>
    /// Crisp 16x16 / 24x24 geometric vector path glyphs (single-weight strokes & fills).
    /// </summary>
    public static class Icons
    {
        public const string Back = "M15 18l-6-6 6-6";
        public const string Forward = "M9 18l6-6-6-6";
        public const string Reload = "M21 12a9 9 0 1 1-2.64-6.36M21 3v6h-6";
        public const string Stop = "M18 6L6 18M6 6l12 12";
        public const string Plus = "M12 5v14M5 12h14";
        public const string Close = "M18 6L6 18M6 6l12 12";
        public const string Sidebar = "M3 5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5zM9 3v18";
        public const string Split = "M3 5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5zM12 3v18";
        public const string Search = "M11 19a8 8 0 1 0 0-16 8 8 0 0 0 0 16zM21 21l-4.35-4.35";
        public const string Lock = "M5 11h14v10H5zM7 11V7a5 5 0 0 1 10 0v4";
        public const string Unlock = "M5 11h14v10H5zM7 11V7a5 5 0 0 1 9.9-1";
        public const string Shield = "M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z";
        public const string EyeOff = "M17.94 17.94A10.07 10.07 0 0 1 12 20c-7 0-11-8-11-8a18.45 18.45 0 0 1 5.06-5.94M9.9 4.24A9.12 9.12 0 0 1 12 4c7 0 11 8 11 8a18.5 18.5 0 0 1-2.16 3.19m-6.72-1.07a3 3 0 1 1-4.24-4.24M1 1l22 22";
        public const string Book = "M2 3h6a4 4 0 0 1 4 4v14a3 3 0 0 0-3-3H2zM22 3h-6a4 4 0 0 0-4 4v14a3 3 0 0 1 3-3h7z";
        public const string Moon = "M21 12.79A9 9 0 1 1 11.21 3 7 7 0 0 0 21 12.79z";
        public const string Pip = "M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2v3M13 11h7v6h-7z";
        public const string Bookmark = "M19 21l-7-5-7 5V5a2 2 0 0 1 2-2h10a2 2 0 0 1 2 2z";
        public const string History = "M3 12a9 9 0 1 0 3-6.7L3 8M3 3v5h5M12 7v5l3 2";
        public const string Download = "M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4M7 10l5 5 5-5M12 15V3";
        public const string Key = "M21 2l-2 2m-7.61 7.61a5.5 5.5 0 1 1-7.778 7.778 5.5 5.5 0 0 1 7.777-7.777zm0 0L15.5 7.5m0 0l3 3L22 7l-3-3m-3.5 3.5L19 4";
        public const string Settings = "M12 15a3 3 0 1 0 0-6 3 3 0 0 0 0 6zM19.4 15a1.65 1.65 0 0 0 .33 1.82l.06.06a2 2 0 1 1-2.83 2.83l-.06-.06a1.65 1.65 0 0 0-1.82-.33 1.65 1.65 0 0 0-1 1.51V21a2 2 0 1 1-4 0v-.09A1.65 1.65 0 0 0 9 19.4a1.65 1.65 0 0 0-1.82.33l-.06.06a2 2 0 1 1-2.83-2.83l.06-.06a1.65 1.65 0 0 0 .33-1.82 1.65 1.65 0 0 0-1.51-1H3a2 2 0 1 1 0-4h.09A1.65 1.65 0 0 0 4.6 9a1.65 1.65 0 0 0-.33-1.82l-.06-.06a2 2 0 1 1 2.83-2.83l.06.06a1.65 1.65 0 0 0 1.82.33H9a1.65 1.65 0 0 0 1-1.51V3a2 2 0 1 1 4 0v.09a1.65 1.65 0 0 0 1 1.51 1.65 1.65 0 0 0 1.82-.33l.06-.06a2 2 0 1 1 2.83 2.83l-.06.06a1.65 1.65 0 0 0-.33 1.82V9a1.65 1.65 0 0 0 1.51 1H21a2 2 0 1 1 0 4h-.09a1.65 1.65 0 0 0-1.51 1z";
        public const string Volume = "M11 5L6 9H2v6h4l5 4V5zM19.07 4.93a10 10 0 0 1 0 14.14M15.54 8.46a5 5 0 0 1 0 7.07";
        public const string VolumeMute = "M11 5L6 9H2v6h4l5 4V5zM23 9l-6 6M17 9l6 6";
        public const string Pin = "M12 17v5M9 10.76a2 2 0 0 1-1.11 1.79l-1.78.9A2 2 0 0 0 5 15.24V16a1 1 0 0 0 1 1h12a1 1 0 0 0 1-1v-.76a2 2 0 0 0-1.11-1.79l-1.78-.9A2 2 0 0 1 15 10.76V7a1 1 0 0 1 1-1 2 2 0 0 0 0-4H8a2 2 0 0 0 0 4 1 1 0 0 1 1 1z";
        public const string Copy = "M9 9h10v10H9zM5 15H4a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2h9a2 2 0 0 1 2 2v1";
        public const string Trash = "M3 6h18M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6m3 0V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2";
        public const string ChevronRight = "M9 18l6-6-6-6";
        public const string ChevronDown = "M6 9l6 6 6-6";
        public const string Globe = "M12 22a10 10 0 1 0 0-20 10 10 0 0 0 0 20zM2 12h20M12 2a15.3 15.3 0 0 1 4 10 15.3 15.3 0 0 1-4 10 15.3 15.3 0 0 1-4-10 15.3 15.3 0 0 1 4-10z";
        public const string Camera = "M23 19a2 2 0 0 1-2 2H3a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h4l2-3h6l2 3h4a2 2 0 0 1 2 2zM12 17a4 4 0 1 0 0-8 4 4 0 0 0 0 8z";
        public const string Minimize = "M5 12h14";
        public const string Maximize = "M5 5h14v14H5z";
        public const string MaximizeRestore = "M5 8h11v11H5zM8 8V5h11v11h-3";
        public const string Menu = "M4 6h16M4 12h16M4 18h16";
        public const string Puzzle = "M19.439 7.85c-.049.322.059.648.289.878l1.568 1.568c.47.47.706 1.087.706 1.704s-.235 1.233-.706 1.704l-1.611 1.611a.98.98 0 0 1-.837.276c-.47-.07-.802-.48-.968-.925a2.501 2.501 0 1 0-3.214 3.214c.446.166.855.497.925.968a.979.979 0 0 1-.276.837l-1.61 1.61a2.404 2.404 0 0 1-1.705.707 2.402 2.402 0 0 1-1.704-.706l-1.568-1.568a1.026 1.026 0 0 0-.877-.29c-.493.074-.84.504-1.02.968a2.5 2.5 0 1 1-3.237-3.237c.464-.18.894-.527.967-1.02a1.026 1.026 0 0 0-.289-.877l-1.568-1.568A2.402 2.402 0 0 1 1.998 12c0-.617.236-1.234.706-1.704L4.23 8.77c.24-.24.581-.353.917-.303.515.077.877.528 1.073 1.01a2.5 2.5 0 1 0 3.259-3.259c-.482-.196-.933-.558-1.01-1.073-.05-.336.062-.676.303-.917l1.525-1.525A2.402 2.402 0 0 1 12 2c.617 0 1.234.236 1.704.706l1.568 1.568c.23.23.556.338.877.29.493-.074.84-.504 1.02-.968a2.5 2.5 0 1 1 3.237 3.237c-.464.18-.894.527-.967 1.02z";
        public const string Check = "M20 6L9 17l-5-5";
        public const string Code = "M16 18l6-6-6-6M8 6l-6 6 6 6";
        public const string Home = "M3 9l9-7 9 7v11a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z";
        public const string Briefcase = "M20 7H4a2 2 0 0 0-2 2v10a2 2 0 0 0 2 2h16a2 2 0 0 0 2-2V9a2 2 0 0 0-2-2zM16 21V5a2 2 0 0 0-2-2h-4a2 2 0 0 0-2 2v16";
        public const string Layers = "M12 2L2 7l10 5 10-5-10-5zM2 17l10 5 10-5M2 12l10 5 10-5";
        public const string External = "M18 13v6a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h6M15 3h6v6M10 14L21 3";
    }
}
