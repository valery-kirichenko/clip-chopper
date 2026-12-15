using System.Drawing;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.Storage.Xps;

namespace ClipChopper.WinUIApp.UiTests.Platform;

internal static class WindowCapture
{
    public static Bitmap Print(IntPtr windowHandle, Size size)
    {
        var bitmap = new Bitmap(size.Width, size.Height);
        try
        {
            using var graphics = Graphics.FromImage(bitmap);
            var hdc = graphics.GetHdc();
            try
            {
                if (!PInvoke.PrintWindow((HWND) windowHandle, (HDC) hdc, (PRINT_WINDOW_FLAGS) PInvoke.PW_RENDERFULLCONTENT))
                {
                    throw new InvalidOperationException("PrintWindow failed for the app window.");
                }
            }
            finally
            {
                graphics.ReleaseHdc(hdc);
            }

            return bitmap;
        }
        catch
        {
            bitmap.Dispose();
            throw;
        }
    }
}
