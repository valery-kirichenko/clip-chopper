using System;
using Windows.Graphics;

namespace ClipChopper.WinUIApp
{
    internal static class WindowBounds
    {
        public static RectInt32 CenterIn(RectInt32 area, double scale, int logicalWidth, int logicalHeight)
        {
            var width = Math.Min(area.Width, (int) (logicalWidth * scale));
            var height = Math.Min(area.Height, (int) (logicalHeight * scale));
            var x = area.X + (area.Width - width) / 2;
            var y = area.Y + (area.Height - height) / 2;
            return new RectInt32(x, y, width, height);
        }
    }
}
