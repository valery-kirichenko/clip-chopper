using System;

namespace ClipChopper.Domain.Selection;

/// <summary>The complete 2 × 2 pixel cells inside the selection, before scaling.</summary>
public sealed record CropRegion
{
    public CropRegion(double width, double height, double x, double y, bool isBt2020)
    {
        IsBt2020 = isBt2020;
        var right = x + width;
        var bottom = y + height;
        if (!ValidSpan(x, right) || !ValidSpan(y, bottom))
        {
            return;
        }

        // All outputs share a grid that also works for 4:2:0 and NV12.
        // Move each edge inward so the crop never includes pixels outside the selection.
        X = (int)Math.Ceiling(x / 2) * 2;
        Y = (int)Math.Ceiling(y / 2) * 2;
        Width = Math.Max(0, (int)Math.Floor(right / 2) * 2 - X);
        Height = Math.Max(0, (int)Math.Floor(bottom / 2) * 2 - Y);
    }

    public int Width { get; }
    public int Height { get; }
    public int X { get; }
    public int Y { get; }
    public bool IsBt2020 { get; init; }
    public bool HasPixels => Width > 0 && Height > 0;

    public void EnsureUsable()
    {
        if (!HasPixels)
        {
            throw new InvalidOperationException("Choose a crop area that contains at least one complete 2 × 2 pixel block.");
        }
    }

    private static bool ValidSpan(double start, double end) =>
        start >= 0 && end <= int.MaxValue && end - start >= 2;

    public bool Fits(int frameWidth, int frameHeight) =>
        HasPixels && X + Width <= frameWidth && Y + Height <= frameHeight;
}
