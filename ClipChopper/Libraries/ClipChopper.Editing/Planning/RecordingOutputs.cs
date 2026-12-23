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
        if (settings.TargetMegabytes != null)
        {
            return PreviewTargetSize(settings, range).Estimate;
        }
        if (MainFileError(settings, range) != null)
        {
            return null;
        }

        return ExportDetails.EstimateMain(range.Stop - range.Start, settings.Video, settings.Audio, settings.ShareExtension, _media);
    }

    private string? MainFileError(AdvancedSaveSettings settings, EncodingRange range)
    {
        if (range.Start < TimeSpan.Zero || range.Stop <= range.Start || range.Stop > range.Duration)
        {
            return "Choose a range inside the recording.";
        }
        var video = settings.VideoForExport();
        if (!video.Reencode || !video.IsValid())
        {
            return "Choose a valid encoder and preset.";
        }
        if (_media.PrimaryVideoStream == null || !settings.Audio.MatchesTracks(_audioIndices))
        {
            return "Check the selected video and audio tracks.";
        }
        return ShareInput.FormatError(_media, video.Encoder, settings.Audio, settings.ShareExtension);
    }

    public TargetSizePreview PreviewTargetSize(AdvancedSaveSettings settings, EncodingRange range)
    {
        if (settings.TargetMegabytes is not decimal limit || limit <= 0)
        {
            return new(null, null, "Enter a positive size in MB.");
        }
        if (MainFileError(settings, range) is { } error)
        {
            return new(null, null, error);
        }
        try
        {
            var target = new TargetSizePlan(limit, range.Stop - range.Start, settings.ShareExtension, settings.Audio, _media);
            return new(target.Budget.VideoKbps, target.Estimate, null);
        }
        catch (ArgumentOutOfRangeException)
        {
            return new(null, null, "Choose a different size for this duration.");
        }
        catch (ArgumentException failure)
        {
            return new(null, null, failure.Message);
        }
    }

    public OutputSummary Describe(AdvancedSaveSettings settings, ClipStreams streams, bool crop)
    {
        var trimType = settings.OutputExtension ?? _sourceType;
        if (settings.Mode != SaveMode.ShareOnly)
        {
            try
            {
                var trim = PlannedTrim.Create(settings, streams, _media, trimType, crop);
                if (settings.Mode == SaveMode.Trim || trim.DuplicatesMain)
                {
                    return new OutputSummary(1, trim.DuplicatesMain, null);
                }
            }
            catch (InvalidOperationException failure)
            {
                var formats = VideoExtension.All.Where(CanTrim).Select(type => type.Label);
                return Incompatible("trim", formats, failure.Message);
            }
        }

        var video = settings.Video;
        var encoder = video.Reencode ? video.Encoder : crop ? EditorDefaults.CropEncoder : null;
        if (ShareInput.FormatError(_media, encoder, settings.Audio, settings.ShareExtension) is { } error)
        {
            var formats = VideoExtension.All
                .Where(type => ShareInput.FormatError(_media, encoder, settings.Audio, type) == null)
                .Select(type => type.Label);
            return Incompatible("main file", formats, error);
        }
        return new OutputSummary(settings.Mode == SaveMode.TrimAndShare ? 2 : 1, false, null);

        bool CanTrim(VideoExtension type)
        {
            try
            {
                PlannedTrim.Create(settings, streams, _media, type, crop);
                return true;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }
    }

    private static OutputSummary Incompatible(string file, IEnumerable<string> formats, string error)
    {
        var choices = string.Join(", ", formats);
        var message = choices.Length == 0
            ? $"No supported format can save the {file} with these tracks."
            : $"Supported formats for the {file}: {choices}.";
        return new OutputSummary(null, false, error) { FormatHint = message };
    }
}
