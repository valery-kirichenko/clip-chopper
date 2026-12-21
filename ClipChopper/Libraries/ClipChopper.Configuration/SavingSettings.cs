using ClipChopper.Domain;

namespace ClipChopper.Configuration;

public sealed record SavingSettings
{
    public VideoExtension? OutputExtension { get; init; }
    public SaveFolder? OutputFolder { get; init; } = SaveFolder.Source;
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
        OutputFolder = SaveFolder.FromSetting(OutputFolder),
        SaveHistoryEnabled = bool.TryParse(SaveHistoryEnabled, out var enabled) && enabled,
    };
}
