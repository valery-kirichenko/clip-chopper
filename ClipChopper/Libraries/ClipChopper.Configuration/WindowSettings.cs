using System.ComponentModel.DataAnnotations;

namespace ClipChopper.Configuration
{
    public sealed record WindowSettings(
        [property: Range(short.MinValue, short.MaxValue)] int X,
        [property: Range(short.MinValue, short.MaxValue)] int Y,
        [property: Range(EditorDefaults.MinimumWindowWidth, short.MaxValue)] int Width,
        [property: Range(EditorDefaults.MinimumWindowHeight, short.MaxValue)] int Height,
        [property: Range(EditorDefaults.StandardDpi, 5 * EditorDefaults.StandardDpi)] int Dpi,
        bool Maximized
    );
}
