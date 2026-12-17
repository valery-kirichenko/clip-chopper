using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace ClipChopper.WinUIApp.UiTests.Platform;

internal static class WindowStyleReader
{
    public static bool IsMinimized(IntPtr windowHandle)
    {
        return PInvoke.IsIconic((HWND) windowHandle);
    }

    public static bool HasNoActivateStyle(IntPtr windowHandle)
    {
        var style = PInvoke.GetWindowLongPtr((HWND) windowHandle, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
        if (style == 0 && Marshal.GetLastPInvokeError() != 0)
        {
            throw Win32Errors.CreateFromLastCall("GetWindowLongPtr");
        }

        return ((WINDOW_EX_STYLE) style).HasFlag(WINDOW_EX_STYLE.WS_EX_NOACTIVATE);
    }
}
