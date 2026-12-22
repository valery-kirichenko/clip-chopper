using ClipChopper.Domain.Media;
using ClipChopper.Domain.Output;
using ClipChopper.Domain.Selection;

namespace ClipChopper.Domain;

public sealed record AdvancedSaveSettings
{
    public required VideoSettings Video { get; init; }
    public required VideoPresets Presets { get; init; }
    public required AudioSelection Audio { get; init; }
    public required ShareSettings Share { get; init; }
    public required NamingSettings Naming { get; init; }

    /// <summary>
    /// The trim keeps the source type unless the user chooses another type.
    /// </summary>
    public VideoExtension? OutputExtension { get; init; }
    public VideoExtension ShareExtension { get; init; } = VideoExtension.Mp4;
    public SaveFolder? OutputFolder { get; init; } = SaveFolder.Source;
    public string? HistoryDirectory { get; init; }

    public string? EncoderError => Video.Reencode ? new ContainerRules(ShareExtension).EncoderError(Video.Encoder) : null;

    public SaveMode Mode => !Video.Reencode
        ? SaveMode.Trim
        : Share.SeparateFile ? SaveMode.TrimAndShare : SaveMode.ShareOnly;
}
