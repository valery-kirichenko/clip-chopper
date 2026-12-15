using ClipChopper.WinUIApp.UiTests.Native;

namespace ClipChopper.WinUIApp.UiTests.Platform;

internal static class OwnedDialogFinder
{
    private const string DialogClassName = "#32770";

    public static IntPtr? FindVisible(IntPtr desktop, IntPtr owner)
    {
        foreach (var candidate in DesktopWindows.Enumerate(desktop))
        {
            if (NativeMethods.GetWindow(candidate, GetWindowCommand.Owner) == owner
                && NativeMethods.IsWindowVisible(candidate)
                && DesktopWindows.ReadClassName(candidate) == DialogClassName)
            {
                return candidate;
            }
        }

        return null;
    }

    public static bool IsOpen(IntPtr dialog)
    {
        return NativeMethods.IsWindow(dialog) && NativeMethods.IsWindowVisible(dialog);
    }
}
