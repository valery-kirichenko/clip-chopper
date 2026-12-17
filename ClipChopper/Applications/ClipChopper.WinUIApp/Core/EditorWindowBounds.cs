using System;
using ClipChopper.Configuration;
using Windows.Graphics;

namespace ClipChopper.WinUIApp
{
    internal static class EditorWindowBounds
    {
        public static RectInt32 Fit(WindowSettings? saved, RectInt32 work, int dpi)
        {
            double scale = (double)dpi / (saved?.Dpi ?? EditorDefaults.StandardDpi);
            int width = FitSize(saved?.Width ?? EditorDefaults.WindowWidth, EditorDefaults.MinimumWindowWidth, work.Width);
            int height = FitSize(saved?.Height ?? EditorDefaults.WindowHeight, EditorDefaults.MinimumWindowHeight, work.Height);
            int right = work.X + work.Width;
            int bottom = work.Y + work.Height;
            if (saved == null || saved.X >= right || saved.Y >= bottom ||
                saved.X + saved.Width <= work.X || saved.Y + saved.Height <= work.Y)
            {
                return new RectInt32(work.X + (work.Width - width) / 2, work.Y + (work.Height - height) / 2, width, height);
            }

            int x = Math.Clamp(saved.X, work.X, right - width);
            int y = Math.Clamp(saved.Y, work.Y, bottom - height);
            return new RectInt32(x, y, width, height);

            int FitSize(int size, int minimum, int available)
            {
                return Math.Min(available, Math.Max(minimum, (int)Math.Round(size * scale)));
            }
        }
    }
}
