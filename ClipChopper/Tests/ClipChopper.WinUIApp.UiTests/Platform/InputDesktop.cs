using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.System.StationsAndDesktops;
using static Windows.Win32.System.StationsAndDesktops.DESKTOP_ACCESS_FLAGS;

namespace ClipChopper.WinUIApp.UiTests.Platform;

internal static class InputDesktop
{
    public static bool IsAvailable()
    {
        using var desktop = PInvoke.OpenInputDesktop_SafeHandle(0, false, DESKTOP_SWITCHDESKTOP);
        return !desktop.IsInvalid;
    }

    public static string ReadName()
    {
        using var desktop = Open(DESKTOP_READOBJECTS);
        Span<char> name = stackalloc char[256];
        if (!PInvoke.GetUserObjectInformation(desktop, USER_OBJECT_INFORMATION_INDEX.UOI_NAME, MemoryMarshal.AsBytes(name), out var bytes))
        {
            throw Win32Errors.CreateFromLastCall(nameof(PInvoke.GetUserObjectInformation));
        }

        return new string(name[..((int) bytes / sizeof(char) - 1)]);
    }

    public static IReadOnlyList<IntPtr> FindVisibleWindows(int processId)
    {
        using var desktop = Open(DESKTOP_ENUMERATE | DESKTOP_READOBJECTS);
        return DesktopWindows.FindVisible(desktop, processId);
    }

    private static CloseDesktopSafeHandle Open(DESKTOP_ACCESS_FLAGS access)
    {
        var desktop = PInvoke.OpenInputDesktop_SafeHandle(0, false, access);
        return desktop.IsInvalid ? throw Win32Errors.CreateFromLastCall(nameof(PInvoke.OpenInputDesktop)) : desktop;
    }
}
