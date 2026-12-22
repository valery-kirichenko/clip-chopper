using System;

namespace ClipChopper.Domain.Selection;

public sealed record CropRegion(double Width, double Height, double X, double Y, bool IsBt2020)
{
    public bool HasPixels => Math.Round(Width) > 0 && Math.Round(Height) > 0;
}
