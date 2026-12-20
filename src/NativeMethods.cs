using System;
using System.Runtime.InteropServices;
using System.Windows;

namespace SixSeven
{
    static class NativeMethods
    {
        [StructLayout(LayoutKind.Sequential)]
        struct RECT { public int Left, Top, Right, Bottom; }

        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr window, int index);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr window, int index, int value);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string title);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out RECT rect);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out int value, int size);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr window);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr window, IntPtr dc);
        [DllImport("gdi32.dll")] static extern int GetDeviceCaps(IntPtr dc, int index);

        const int GWL_EXSTYLE = -20;
        const int WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x8000000;
        const int DWMWA_CLOAKED = 14, LOGPIXELSX = 88;

        public static readonly double SystemScale = ReadScale();

        static double ReadScale()
        {
            IntPtr dc = GetDC(IntPtr.Zero);
            try { return GetDeviceCaps(dc, LOGPIXELSX) / 96.0; }
            finally { ReleaseDC(IntPtr.Zero, dc); }
        }

        public static void MakeClickThrough(IntPtr window)
        {
            SetWindowLong(window, GWL_EXSTYLE, GetWindowLong(window, GWL_EXSTYLE)
                | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
        }

        public static bool FlyoutVisible
        {
            get { Rect ignored; return TryFindVolumeFlyout(SystemScale, out ignored); }
        }

        /// <summary>
        /// Finds the native volume flyout. Explorer uses the same window class for other
        /// things (task view, snap layouts...), so it is told apart by its size.
        /// </summary>
        /// <param name="bounds">In WPF units; includes the shadow at the sides and the bottom.</param>
        public static bool TryFindVolumeFlyout(double scale, out Rect bounds)
        {
            IntPtr window = IntPtr.Zero;
            while ((window = FindWindowEx(IntPtr.Zero, window, "XamlExplorerHostIslandWindow", null)) != IntPtr.Zero)
            {
                int cloaked;
                RECT r;
                if (!IsWindowVisible(window)) continue;
                if (DwmGetWindowAttribute(window, DWMWA_CLOAKED, out cloaked, 4) == 0 && cloaked != 0) continue;
                if (!GetWindowRect(window, out r)) continue;
                bounds = new Rect(r.Left / scale, r.Top / scale, Math.Max(0, r.Right - r.Left) / scale, Math.Max(0, r.Bottom - r.Top) / scale);
                if (bounds.Width > 120 && bounds.Width < 400 && bounds.Height > 40 && bounds.Height < 90) return true;
            }
            bounds = Rect.Empty;
            return false;
        }
    }
}
