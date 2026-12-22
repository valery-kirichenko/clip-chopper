using System.Drawing;
using Screen = System.Windows.Forms.Screen;

namespace ClipChopper.WinUIApp.UiTests.Platform;

internal static class MonitorWorkAreas
{
    public static Rectangle EditorTarget()
    {
        var area = Read().OrderBy(work => work.Top).First();
        return new Rectangle(area.Left + 34, area.Top + 48, Math.Min(area.Width - 64, 1120), Math.Min(area.Height - 72, 680));
    }

    public static IReadOnlyList<Rectangle> Read()
    {
        DpiAwareness.EnablePerMonitorV2();
        return Screen.AllScreens.Select(screen => screen.WorkingArea).ToArray();
    }
}
