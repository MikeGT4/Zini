// © 2026 Mike Pollow, Digitalroots. All rights reserved.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

static class WindowSource
{
    delegate bool EnumProc(IntPtr hWnd, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc proc, IntPtr lParam);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hWnd, int index);
    [DllImport("user32.dll")] static extern int GetWindowTextLength(IntPtr hWnd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr hWnd, StringBuilder name, int max);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hWnd, int attribute, out RECT value, int size);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hWnd, int attribute, out int value, int size);

    const int GWL_EXSTYLE = -20;
    const int WS_EX_TOOLWINDOW = 0x80, WS_EX_TRANSPARENT = 0x20, WS_EX_NOACTIVATE = 0x8000000;
    const int DWMWA_EXTENDED_FRAME_BOUNDS = 9, DWMWA_CLOAKED = 14;
    static readonly string[] ShellClasses = { "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow" };

    public static void Read(IntPtr self, out List<Rectangle> rects, out List<IntPtr> handles)
    {
        List<Rectangle> r = new List<Rectangle>();
        List<IntPtr> h = new List<IntPtr>();
        EnumWindows(delegate(IntPtr w, IntPtr l)
        {
            if (w == self || !IsWindowVisible(w) || IsIconic(w)) return true;
            int ex = GetWindowLong(w, GWL_EXSTYLE);
            if ((ex & (WS_EX_TOOLWINDOW | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE)) != 0) return true;
            if (GetWindowTextLength(w) == 0) return true;
            int cloaked;
            if (DwmGetWindowAttribute(w, DWMWA_CLOAKED, out cloaked, 4) == 0 && cloaked != 0) return true;
            StringBuilder name = new StringBuilder(64);
            GetClassName(w, name, name.Capacity);
            if (Array.IndexOf(ShellClasses, name.ToString()) >= 0) return true;
            RECT b;
            if (DwmGetWindowAttribute(w, DWMWA_EXTENDED_FRAME_BOUNDS, out b, Marshal.SizeOf(typeof(RECT))) != 0) return true;
            if (b.Right - b.Left < Edges.MinLength || b.Bottom - b.Top < 40) return true;
            r.Add(Rectangle.FromLTRB(b.Left, b.Top, b.Right, b.Bottom));
            h.Add(w);
            return true;
        }, IntPtr.Zero);
        rects = r;
        handles = h;
    }
}
