using ClipChopper.Domain.Media;
using ClipChopper.Domain.Output;

namespace ClipChopper.Configuration.Binding;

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
