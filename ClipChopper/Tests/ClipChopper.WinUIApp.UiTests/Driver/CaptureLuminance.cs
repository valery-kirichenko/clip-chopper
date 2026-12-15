using System.Drawing;

namespace ClipChopper.WinUIApp.UiTests.Driver;

internal readonly record struct CaptureLuminance(double Mean, double Deviation)
{
    public static CaptureLuminance Measure(Bitmap bitmap, Rectangle area)
    {
        if (area.Width <= 0 || area.Height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(area), area, "The sample must contain at least one pixel.");
        }

        // Welford's algorithm computes the population variance without keeping a list of pixels.
        var count = 0;
        var mean = 0.0;
        var sumOfSquares = 0.0;
        for (var row = area.Top; row < area.Bottom; row++)
        {
            for (var column = area.Left; column < area.Right; column++)
            {
                var color = bitmap.GetPixel(column, row);
                var value = (0.2126 * color.R) + (0.7152 * color.G) + (0.0722 * color.B);
                var delta = value - mean;
                count++;
                mean += delta / count;
                sumOfSquares += delta * (value - mean);
            }
        }

        return new CaptureLuminance(mean, Math.Sqrt(sumOfSquares / count));
    }
}
