using ClipChopper.Domain;
using FluentValidation;

namespace ClipChopper.Configuration;

public sealed record SavingSettings
{
    public VideoExtension? OutputExtension { get; init; }
    public VideoExtension ShareExtension { get; init; } = VideoExtension.Mp4;
    public string? OutputFolder { get; init; }
    public bool SaveHistoryEnabled { get; init; }
}

internal sealed class SavingSettingsInput
{
    public string? OutputExtension { get; set; }
    public string? ShareExtension { get; set; }
    public string? OutputFolder { get; set; }
    public string? SaveHistoryEnabled { get; set; }

    public SavingSettings Bind() => new()
    {
        OutputExtension = VideoExtension.FromSuffix(OutputExtension),
        ShareExtension = VideoExtension.FromSuffix(ShareExtension) ?? VideoExtension.Mp4,
        OutputFolder = OutputFolder,
        SaveHistoryEnabled = bool.TryParse(SaveHistoryEnabled, out var enabled) && enabled,
    };
}

internal sealed class SavingSettingsValidator : AbstractValidator<SavingSettings>
{
    public SavingSettingsValidator()
    {
        RuleFor(saving => saving.OutputFolder).Must(path => path == null || SettingsPaths.IsAbsoluteFolder(path));
    }
}
