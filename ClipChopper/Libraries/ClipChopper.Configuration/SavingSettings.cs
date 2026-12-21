using ClipChopper.Domain;

namespace ClipChopper.Configuration;

public sealed record SavingSettings
{
    public VideoExtension? OutputExtension { get; init; }
    public VideoExtension ShareExtension { get; init; } = VideoExtension.Mp4;
    public SaveFolder? OutputFolder { get; init; } = SaveFolder.Source;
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
        OutputFolder = SaveFolder.FromSetting(OutputFolder),
        SaveHistoryEnabled = bool.TryParse(SaveHistoryEnabled, out var enabled) && enabled,
    };
}
