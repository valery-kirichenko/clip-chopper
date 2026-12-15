using Windows.Win32;
using Windows.Win32.Foundation;

namespace ClipChopper.WinUIApp.UiTests.Platform;

internal static class WindowDpiReader
{
    public static uint Read(IntPtr windowHandle)
    {
        var dpi = PInvoke.GetDpiForWindow((HWND) windowHandle);
        return dpi != 0 ? dpi : throw new InvalidOperationException("GetDpiForWindow failed for the app window.");
    }
}
