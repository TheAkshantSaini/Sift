using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Sift.Core
{
    /// <summary>
    /// Native Windows credential verification (Windows Hello / PIN / Password)
    /// and Windows 11 DWM Glass backdrop support (Acrylic / Mica).
    /// </summary>
    public static class WindowsAuth
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct CREDUI_INFO
        {
            public int cbSize;
            public IntPtr hwndParent;
            public string pszMessageText;
            public string pszCaptionText;
            public IntPtr hbmBanner;
        }

        [DllImport("credui.dll", CharSet = CharSet.Unicode)]
        private static extern uint CredUIPromptForWindowsCredentials(
            ref CREDUI_INFO creditUR,
            uint authError,
            ref uint authPackage,
            IntPtr inAuthBuffer,
            uint inAuthBufferSize,
            out IntPtr outAuthBuffer,
            out uint outAuthBufferSize,
            ref bool save,
            uint flags);

        [DllImport("ole32.dll")]
        private static extern void CoTaskMemFree(IntPtr pv);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [StructLayout(LayoutKind.Sequential)]
        private struct AccentPolicy
        {
            public int AccentState;
            public int AccentFlags;
            public int GradientColor;
            public int AnimationId;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WindowCompositionAttributeData
        {
            public int Attribute;
            public IntPtr Data;
            public int SizeOfData;
        }

        [DllImport("user32.dll")]
        private static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WindowCompositionAttributeData data);

        private const uint CREDUIWIN_GENERIC = 0x1;
        private const uint CREDUIWIN_ENUMERATE_CURRENT_USER = 0x200;

        public static bool PromptWindowsVerification(Window owner, string reason)
        {
            try
            {
                IntPtr hwnd = owner != null ? new WindowInteropHelper(owner).Handle : IntPtr.Zero;
                var info = new CREDUI_INFO
                {
                    cbSize = Marshal.SizeOf(typeof(CREDUI_INFO)),
                    hwndParent = hwnd,
                    pszCaptionText = "Sift Vault",
                    pszMessageText = reason ?? "Verify your identity to access saved passwords."
                };

                uint pkg = 0;
                IntPtr outBuf;
                uint outSize;
                bool save = false;
                uint res = CredUIPromptForWindowsCredentials(
                    ref info,
                    0,
                    ref pkg,
                    IntPtr.Zero,
                    0,
                    out outBuf,
                    out outSize,
                    ref save,
                    CREDUIWIN_GENERIC | CREDUIWIN_ENUMERATE_CURRENT_USER);

                if (outBuf != IntPtr.Zero) CoTaskMemFree(outBuf);
                return res == 0; // ERROR_SUCCESS
            }
            catch
            {
                return false;
            }
        }

        public static void ApplyGlassBackdrop(Window window, bool glassEnabled)
        {
            if (window == null) return;
            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;

            var src = HwndSource.FromHwnd(hwnd);
            if (src?.CompositionTarget != null)
            {
                src.CompositionTarget.BackgroundColor = glassEnabled ? Colors.Transparent : ThemeManager.FrameColor;
            }

            // Windows 11 22H2+ DWMWA_SYSTEMBACKDROP_TYPE (38): 3 = Acrylic, 1 = None
            int backdropType = glassEnabled ? 3 : 1;
            int hr = DwmSetWindowAttribute(hwnd, 38, ref backdropType, sizeof(int));

            // Subtle crisp native border matching theme
            int borderColor = ThemeManager.IsDark ? unchecked((int)0x0046464C) : unchecked((int)0x00D8DCE2);
            DwmSetWindowAttribute(hwnd, 34 /* DWMWA_BORDER_COLOR */, ref borderColor, sizeof(int));

            // Windows 10 / older Win11 fallback when DWMWA_SYSTEMBACKDROP_TYPE is unsupported
            if (hr != 0)
            {
                try
                {
                    var accent = new AccentPolicy
                    {
                        AccentState = glassEnabled ? 4 : 0, // 4 = ACCENT_ENABLE_ACRYLICBLURBEHIND
                        AccentFlags = glassEnabled ? 2 : 0,
                        GradientColor = glassEnabled
                            ? (ThemeManager.IsDark ? unchecked((int)0xC416171B) : unchecked((int)0xCCF4F6FA))
                            : 0
                    };
                    int size = Marshal.SizeOf(accent);
                    IntPtr ptr = Marshal.AllocHGlobal(size);
                    try
                    {
                        Marshal.StructureToPtr(accent, ptr, false);
                        var data = new WindowCompositionAttributeData
                        {
                            Attribute = 19, // WCA_ACCENT_POLICY
                            Data = ptr,
                            SizeOfData = size
                        };
                        SetWindowCompositionAttribute(hwnd, ref data);
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(ptr);
                    }
                }
                catch { }
            }
        }
    }
}
