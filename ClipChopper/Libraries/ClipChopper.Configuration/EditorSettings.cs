using System;
using System.Collections.Generic;
using System.Linq;
using FluentValidation;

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

internal sealed class EditorSettingsValidator : AbstractValidator<EditorSettings>
{
    public EditorSettingsValidator()
    {
        RuleFor(editor => editor.FilesPaneWidth).Must(width => EditorSettings.PaneWidths.Contains(width));
        RuleFor(editor => editor.PreciseSeeking).IsInEnum();
        RuleFor(editor => editor.StartupVolume).InclusiveBetween(0, EditorSettings.MaximumVolume);
    }
}
