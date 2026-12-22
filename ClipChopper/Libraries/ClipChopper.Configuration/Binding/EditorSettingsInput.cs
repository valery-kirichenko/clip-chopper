using System;

namespace ClipChopper.Configuration.Binding;

internal sealed class EditorSettingsInput
{
    public string? FilesPaneWidth { get; set; }
    public string? PreciseSeeking { get; set; }
    public string? StartupVolume { get; set; }

    public EditorSettings Bind(EditorSettings defaults) => new()
    {
        FilesPaneWidth = int.TryParse(FilesPaneWidth, out var width) ? width : defaults.FilesPaneWidth,
        PreciseSeeking = Enum.TryParse<SeekingMode>(PreciseSeeking, out var mode) && mode.ToString() == PreciseSeeking
            ? mode : defaults.PreciseSeeking,
        StartupVolume = int.TryParse(StartupVolume, out var volume) ? volume : defaults.StartupVolume,
    };
}
