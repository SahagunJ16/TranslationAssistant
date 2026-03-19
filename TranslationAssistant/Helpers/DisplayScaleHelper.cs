using System;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using WinRT.Interop;

public static class DisplayScaleHelper
{
    private const double BaseDpi = 96.0;

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hWnd);

    public static double GetScaleFactor(Window window)
    {
        IntPtr hWnd = WindowNative.GetWindowHandle(window);
        uint dpi = GetDpiForWindow(hWnd);
        return dpi / BaseDpi;
    }

    public static int DipToPx(double dip, double scale) =>
        (int)Math.Round(dip * scale);

    public static double PxToDip(int px, double scale) =>
        px / scale;
}