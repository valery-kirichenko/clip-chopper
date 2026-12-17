using System.Drawing;
using Windows.Win32;
using Windows.Win32.Graphics.Gdi;

namespace ClipChopper.WinUIApp.UiTests.Platform;

internal static class MonitorWorkAreas
{
    public static Rectangle EditorTarget()
    {
        var area = Read().OrderBy(work => work.Top).First();
        return new Rectangle(area.Left + 34, area.Top + 48, Math.Min(area.Width - 64, 1120), Math.Min(area.Height - 72, 680));
    }

    public static unsafe List<Rectangle> Read()
    {
        DpiAwareness.EnablePerMonitorV2();
        var areas = new List<Rectangle>();
        var success = PInvoke.EnumDisplayMonitors(
            default,
            null,
            (monitor, _, _, _) =>
            {
                var info = new MONITORINFO { cbSize = (uint)sizeof(MONITORINFO) };
                if (!PInvoke.GetMonitorInfo(monitor, ref info))
                {
                    return false;
                }

                var work = info.rcWork;
                areas.Add(Rectangle.FromLTRB(work.left, work.top, work.right, work.bottom));
                return true;
            },
            default
        );
        if (!success)
        {
            throw Win32Errors.CreateFromLastCall(nameof(PInvoke.EnumDisplayMonitors));
        }

        return areas;
    }
}
