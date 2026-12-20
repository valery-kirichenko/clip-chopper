using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace ClipChopper.WinUIApp.UiTests.Platform;

internal static class DesktopWindows
{
    public static void MoveMaximized(IntPtr handle, System.Drawing.Rectangle work)
    {
        if (!PInvoke.SetWindowPos((HWND)handle, default, work.Left, work.Top, work.Width, work.Height,
            SET_WINDOW_POS_FLAGS.SWP_NOZORDER | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE))
        {
            throw Win32Errors.CreateFromLastCall(nameof(PInvoke.SetWindowPos));
        }
    }

    public static bool IsMaximized(IntPtr handle) => PInvoke.IsZoomed((HWND)handle);

    public static void NotifyActivation(IntPtr handle, bool active)
    {
        var state = active ? PInvoke.WA_ACTIVE : PInvoke.WA_INACTIVE;
        PInvoke.SendMessage((HWND)handle, PInvoke.WM_ACTIVATE, (WPARAM)(uint)state, default);
    }

    public static void Maximize(IntPtr handle) => PInvoke.SendMessage((HWND)handle, PInvoke.WM_SYSCOMMAND, PInvoke.SC_MAXIMIZE, default);
    public static void Restore(IntPtr handle) => PInvoke.SendMessage((HWND)handle, PInvoke.WM_SYSCOMMAND, PInvoke.SC_RESTORE, default);
    public static void Minimize(IntPtr handle) => PInvoke.SendMessage((HWND)handle, PInvoke.WM_SYSCOMMAND, PInvoke.SC_MINIMIZE, default);
    public static bool Close(IntPtr handle) => PInvoke.PostMessage((HWND)handle, PInvoke.WM_CLOSE, default, default);

    public static IReadOnlyList<IntPtr> FindVisible(CloseDesktopSafeHandle? desktop, int processId)
    {
        return Enumerate(desktop).Where(window => IsVisibleWindowOf(window, processId)).ToList();
    }

    // A null handle selects the desktop of the calling thread.
    public static IReadOnlyList<IntPtr> Enumerate(CloseDesktopSafeHandle? desktop)
    {
        var windows = new List<IntPtr>();
        var success = PInvoke.EnumDesktopWindows(
            desktop,
            (window, _) =>
            {
                windows.Add(window);
                return true;
            },
            default
        );
        if (!success && Marshal.GetLastPInvokeError() != 0)
        {
            throw Win32Errors.CreateFromLastCall(nameof(PInvoke.EnumDesktopWindows));
        }

        return windows;
    }

    public static IntPtr Owner(IntPtr window)
    {
        return PInvoke.GetWindow((HWND) window, GET_WINDOW_CMD.GW_OWNER);
    }

    public static string ReadClassName(IntPtr window)
    {
        Span<char> buffer = stackalloc char[256];
        var length = PInvoke.GetClassName((HWND) window, buffer);
        return new string(buffer[..length]);
    }

    private static bool IsVisibleWindowOf(IntPtr window, int processId)
    {
        return PInvoke.GetWindowThreadProcessId((HWND) window, out var ownerId) != 0
            && ownerId == (uint) processId
            && PInvoke.IsWindowVisible((HWND) window);
    }
}
