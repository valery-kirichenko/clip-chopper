using Windows.Win32;
using Windows.Win32.Foundation;

namespace ClipChopper.WinUIApp.UiTests.Platform;

internal static class OwnedDialogFinder
{
    private const string DialogClassName = "#32770";

    public static IntPtr? FindVisible(CloseDesktopSafeHandle? desktop, IntPtr owner)
    {
        foreach (var candidate in DesktopWindows.Enumerate(desktop))
        {
            if (DesktopWindows.Owner(candidate) == owner
                && PInvoke.IsWindowVisible((HWND) candidate)
                && DesktopWindows.ReadClassName(candidate) == DialogClassName)
            {
                return candidate;
            }
        }

        return null;
    }

    public static bool IsOpen(IntPtr dialog)
    {
        return PInvoke.IsWindow((HWND) dialog) && PInvoke.IsWindowVisible((HWND) dialog);
    }
}
