using ClipChopper.Domain.Media;
using ClipChopper.Domain.Output;

namespace ClipChopper.Configuration;

public sealed record SavingSettings
{
    public VideoExtension? OutputExtension { get; init; }
    public VideoExtension ShareExtension { get; init; } = VideoExtension.Mp4;
    public SaveFolder? OutputFolder { get; init; } = SaveFolder.Source;
    public bool SaveHistoryEnabled { get; init; }
}
