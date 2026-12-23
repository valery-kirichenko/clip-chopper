using System.IO;
using ClipChopper.Domain.Media;
using ClipChopper.Domain.Output;
using ClipChopper.Domain.Selection;

namespace ClipChopper.Domain;

public sealed record AdvancedSaveSettings
{
    public required VideoSettings Video { get; init; }
    public required VideoPresets Presets { get; init; }
    public required AudioSelection Audio { get; init; }
    // A stored mix can belong to an inactive video profile. Only an explicit edit applies it to copied video.
    public bool ApplyAudioWhenCopyingVideo { get; init; }
    public required ShareSettings Share { get; init; }
    public required NamingSettings Naming { get; init; }

    public OutputName? TrimName { get; init; }
    public OutputName? ShareName { get; init; }

    /// <summary>One export only, in decimal MB. The extra trim has no limit.</summary>
    public decimal? TargetMegabytes { get; init; }

    public VideoSettings VideoForExport() => TargetMegabytes == null
        ? Video with { }
        : Video with { Height = null, FrameRate = null, BitrateKbps = null };

    public OutputName ResolveTrimName(FileInfo source) =>
        TrimName ?? OutputName.Render(Naming.TrimTemplate, source.Name, source.CreationTime);

    public OutputName ResolveShareName(FileInfo source) =>
        ShareName ?? OutputName.Render(Naming.ShareTemplate, source.Name, source.CreationTime);

    /// <summary>
    /// The trim keeps the source type unless the user chooses another type.
    /// </summary>
    public VideoExtension? OutputExtension { get; init; }
    public VideoExtension ShareExtension { get; init; } = VideoExtension.Mp4;
    public SaveFolder? OutputFolder { get; init; } = SaveFolder.Source;
    public string? HistoryDirectory { get; init; }

    public string? EncoderError => Video.Reencode ? new ContainerRules(ShareExtension).EncoderError(Video.Encoder) : null;

    public SaveMode Mode => !Video.Reencode && (!ApplyAudioWhenCopyingVideo || Audio.Mode == AudioMode.Copy)
        ? SaveMode.Trim
        : Share.SeparateFile ? SaveMode.TrimAndShare : SaveMode.ShareOnly;
}
