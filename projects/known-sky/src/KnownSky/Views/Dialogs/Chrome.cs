using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace KnownSky;
internal static class Chrome
{
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr handle, int attribute, ref int value, int size);
    internal static void DarkTitle(Window window) => window.SourceInitialized += (_, _) => Refresh(window);
    internal static void Refresh(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero)
            return;
        try
        {
            int dark = AppearanceManager.Daylight ? 0 : 1;
            DwmSetWindowAttribute(handle, 20, ref dark, sizeof(int));
        }
        catch (Exception e)when (e is DllNotFoundException or EntryPointNotFoundException)
        {
        }
    }
}
