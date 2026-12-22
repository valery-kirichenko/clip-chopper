using System.Collections.Generic;

namespace ClipChopper.Configuration;

public enum SeekingMode
{
    Auto,
    Always,
}

public sealed record EditorSettings
{
    public const int DefaultWidth = 256;
    public const int MaximumVolume = 100;
    public static IReadOnlyList<int> PaneWidths { get; } = [200, DefaultWidth, 320];

    public int FilesPaneWidth { get; init; } = DefaultWidth;
    public SeekingMode PreciseSeeking { get; init; } = SeekingMode.Auto;
    public int StartupVolume { get; init; } = MaximumVolume;
}
