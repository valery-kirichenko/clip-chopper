using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.HiDpi;

namespace ClipChopper.WinUIApp.UiTests.Platform;

/// <summary>
/// Makes the test host per-monitor DPI aware (v2), so that UI Automation bounds, window rectangles,
/// and PrintWindow bitmaps use the same physical pixels at the display scale of the monitor.
/// </summary>
internal static class DpiAwareness
{
    public static void EnablePerMonitorV2()
    {
        var context = DPI_AWARENESS_CONTEXT.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2;
        if (PInvoke.AreDpiAwarenessContextsEqual(PInvoke.GetDpiAwarenessContextForProcess(default(HANDLE)), context))
        {
            return;
        }

        if (!PInvoke.SetProcessDpiAwarenessContext(context))
        {
            throw Win32Errors.CreateFromLastCall("SetProcessDpiAwarenessContext");
        }
    }
}
