using ClipChopper.Domain;
using FluentValidation;

namespace ClipChopper.Configuration;

public sealed record SavingSettings
{
    public VideoExtension? OutputExtension { get; init; }
    public string? OutputFolder { get; init; }
    public bool SaveHistoryEnabled { get; init; }
}

internal sealed class SavingSettingsInput
{
    public string? OutputExtension { get; set; }
    public string? OutputFolder { get; set; }
    public string? SaveHistoryEnabled { get; set; }

    public SavingSettings Bind() => new()
    {
        OutputExtension = VideoExtension.FromSuffix(OutputExtension),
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
