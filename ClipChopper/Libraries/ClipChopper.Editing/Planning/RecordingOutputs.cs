using System;
using System.Collections.Generic;
using System.Linq;
using ClipChopper.Configuration;
using ClipChopper.Domain;
using ClipChopper.Domain.Media;
using ClipChopper.Editing.Encoding;
using FFMpegCore;

namespace ClipChopper.Editing.Planning;

/// <summary>Source facts shared by the draft's format checks and bitrate display.</summary>
public sealed class RecordingOutputs
{
    private readonly IMediaAnalysis _media;
    private readonly VideoExtension _sourceType;
    private readonly int[] _audioIndices;

    internal RecordingOutputs(IMediaAnalysis media, VideoExtension sourceType)
    {
        _media = media;
        _sourceType = sourceType;
        _audioIndices = media.AudioStreams.Select(track => track.Index).ToArray();
    }

    public long? VideoBitrate => _media.PrimaryVideoStream?.BitRate;

    public FileSizeEstimate? EstimateMainFile(AdvancedSaveSettings settings, EncodingRange range)
    {
        var video = settings.VideoForExport();
        if (_media.PrimaryVideoStream == null || !settings.Audio.MatchesTracks(_audioIndices) ||
            !video.Reencode || !video.IsValid() || range.Start < TimeSpan.Zero ||
            range.Stop <= range.Start || range.Stop > range.Duration ||
            ShareInput.FormatError(_media, video.Encoder, settings.Audio, settings.ShareExtension) != null)
        {
            return null;
        }

        var duration = range.Stop - range.Start;
        if (settings.TargetMegabytes is decimal limit)
        {
            try
            {
                return new TargetSizePlan(limit, duration, settings.ShareExtension, settings.Audio, _media).Estimate;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }
        return ExportDetails.EstimateMain(duration, video, settings.Audio, settings.ShareExtension, _media);
    }

    public OutputSummary Describe(AdvancedSaveSettings settings, ClipStreams streams, bool crop)
    {
        var trimType = settings.OutputExtension ?? _sourceType;
        if (settings.Mode != SaveMode.ShareOnly)
        {
            var trim = TryTrim(trimType);
            if (trim == null)
            {
                var formats = VideoExtension.All.Where(type => TryTrim(type) != null).Select(type => type.Label);
                return Incompatible("trim", formats);
            }
            if (settings.Mode == SaveMode.Trim || trim.DuplicatesMain)
            {
                return new OutputSummary(1, trim.DuplicatesMain, null);
            }
        }

        var video = settings.Video;
        var encoder = video.Reencode ? video.Encoder : crop ? EditorDefaults.CropEncoder : null;
        if (ShareInput.FormatError(_media, encoder, settings.Audio, settings.ShareExtension) != null)
        {
            var formats = VideoExtension.All
                .Where(type => ShareInput.FormatError(_media, encoder, settings.Audio, type) == null)
                .Select(type => type.Label);
            return Incompatible("main file", formats);
        }
        return new OutputSummary(settings.Mode == SaveMode.TrimAndShare ? 2 : 1, false, null);

        PlannedTrim? TryTrim(VideoExtension type)
        {
            try
            {
                return PlannedTrim.Create(settings, streams, _media, type, crop);
            }
            catch (InvalidOperationException)
            {
                // Save reports the exact stream error. The draft can still offer other formats.
                return null;
            }
        }
    }

    private static OutputSummary Incompatible(string file, IEnumerable<string> formats)
    {
        var choices = string.Join(", ", formats);
        var message = choices.Length == 0
            ? $"No supported format can save the {file} with these tracks."
            : $"Supported formats for the {file}: {choices}.";
        return new OutputSummary(null, false, message);
    }
}
