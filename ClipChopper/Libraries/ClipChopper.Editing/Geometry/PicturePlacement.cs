using System;

namespace ClipChopper.Editing.Geometry;

public readonly record struct VideoPoint(double X, double Y);

public readonly record struct PictureBounds(double X, double Y, double Width, double Height);

/// <summary>
/// Centers the video picture in the player area with bars on two sides.
/// Maps pointer positions to video pixels and video pixels back to the area.
/// </summary>
public readonly struct PicturePlacement
{
    private readonly int _videoWidth;
    private readonly int _videoHeight;
    private readonly double _areaSide;
    private readonly double _videoSide;
    private readonly double _left;
    private readonly double _top;

    // The area size keeps the float type of the WinUI layout, which also sets the precision of the area ratio.
    public PicturePlacement(
        float areaWidth,
        float areaHeight,
        int videoWidth,
        int videoHeight,
        double aspectRatio,
        double rotation
    )
    {
        if (!double.IsFinite(aspectRatio) || aspectRatio <= 0)
        {
            aspectRatio = (double)videoWidth / videoHeight;
        }
        if (Math.Abs(rotation % 180) == 90)
        {
            (videoWidth, videoHeight) = (videoHeight, videoWidth);
            aspectRatio = 1 / aspectRatio;
        }
        _videoWidth = videoWidth;
        _videoHeight = videoHeight;
        if (areaWidth / areaHeight > aspectRatio)
        {
            // The picture fills the height and has bars at the left and right.
            _areaSide = areaHeight;
            _videoSide = videoHeight;
            _left = (areaWidth - aspectRatio * areaHeight) / 2;
        }
        else
        {
            _areaSide = areaWidth;
            _videoSide = videoWidth;
            _top = (areaHeight - areaWidth / aspectRatio) / 2;
        }
    }

    public CropSelection FullFrame => new(new VideoPoint(0, 0), new VideoPoint(_videoWidth, _videoHeight));

    public VideoPoint ToVideo(double x, double y) => new(
        Math.Min(_videoWidth, Math.Max(0, x - _left) * _videoSide / _areaSide),
        Math.Min(_videoHeight, Math.Max(0, y - _top) * _videoSide / _areaSide)
    );

    public PictureBounds ToArea(CropSelection selection) => new(
        selection.X * _areaSide / _videoSide + _left,
        selection.Y * _areaSide / _videoSide + _top,
        selection.Width * _areaSide / _videoSide,
        selection.Height * _areaSide / _videoSide
    );
}
