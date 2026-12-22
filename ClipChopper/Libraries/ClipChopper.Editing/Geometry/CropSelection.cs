using System;

namespace ClipChopper.Editing.Geometry;

public readonly record struct CropSelection(VideoPoint Start, VideoPoint End)
{
    public double X => Math.Min(Start.X, End.X);
    public double Y => Math.Min(Start.Y, End.Y);
    public double Width => Math.Abs(Start.X - End.X);
    public double Height => Math.Abs(Start.Y - End.Y);
}
