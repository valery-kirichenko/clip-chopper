using System;
using System.Collections.Generic;
using System.Linq;
using ClipChopper.Configuration;
using ClipChopper.Domain;
using ClipChopper.Domain.Selection;
using ClipChopper.Editing.Encoding;
using ClipChopper.Editing.Publication;
using FFMpegCore;

namespace ClipChopper.Editing.Planning;

internal sealed class ExportRequest
{
    private readonly AdvancedSaveSettings _settings;
    private readonly ClipStreams _streams;
    private readonly OutputPlan _files;

    internal ExportRequest(
        string source,
        AdvancedSaveSettings settings,
        EncodingRange range,
        ClipStreams streams,
        CropRegion? crop,
        OutputPlan files
    )
    {
        Source = source;
        Range = range;
        Crop = crop;
        Trim = settings.Mode == SaveMode.ShareOnly ? null : files.First;
        _files = files;
        FolderToCreate = files.FolderToCreate;
        var audio = settings.Audio;
        _settings = settings with
        {
            Video = settings.Video with { },
            Audio = audio.StreamIndices is { } indices
                ? audio with { StreamIndices = Array.AsReadOnly(indices.ToArray()) }
                : audio,
        };
        _streams = new ClipStreams(
            streams.Video.ToArray(),
            streams.Audio.ToArray(),
            streams.Subtitles.ToArray(),
            streams.Data.ToArray()
        );
    }

    internal string Source { get; }
    internal EncodingRange Range { get; }
    internal CropRegion? Crop { get; }
    internal PlannedFile? Trim { get; }
    internal string? FolderToCreate { get; }
    internal SaveMode Mode => _settings.Mode;
    internal VideoSettings Video => Crop != null && !_settings.Video.Reencode && Mode != SaveMode.Trim
        ? EditorDefaults.CreateCropVideo()
        : _settings.VideoForExport();
    internal AudioSelection Audio => _settings.Audio;
    internal string? HistoryDirectory => _settings.HistoryDirectory;

    internal bool MatchesMutableInputs(AdvancedSaveSettings settings, ClipStreams streams) =>
        _settings.Video == settings.Video &&
        (Audio.StreamIndices is { } indices
            ? settings.Audio.StreamIndices != null && indices.SequenceEqual(settings.Audio.StreamIndices)
            : settings.Audio.StreamIndices == null) &&
        _streams.Video.SequenceEqual(streams.Video) &&
        _streams.Audio.SequenceEqual(streams.Audio) &&
        _streams.Subtitles.SequenceEqual(streams.Subtitles) &&
        _streams.Data.SequenceEqual(streams.Data);

    internal ExportPlan Resolve(IMediaAnalysis media, IReadOnlySet<string> audioEncoders)
    {
        if (Crop != null)
        {
            CheckCropBounds(media, Crop);
        }

        var trim = Trim == null ? null : PlannedTrim.Create(_settings, _streams, media, Trim.Extension, Crop != null);
        PlannedShare? share = null;
        if (Mode != SaveMode.Trim && trim?.DuplicatesMain != true)
        {
            var file = _files.MainFile(_settings);
            share = new PlannedShare(file, ShareInput.FromRecording(media, Video, Audio, file.Extension, audioEncoders));
            if (_settings.TargetMegabytes is decimal limit)
            {
                share = share.ForTargetSize(limit, this, media);
            }
        }
        return new ExportPlan(this, media, trim?.Streams ?? [], share);
    }

    private void CheckCropBounds(IMediaAnalysis media, CropRegion crop)
    {
        foreach (var stream in media.VideoStreams)
        {
            var inTrim = Trim != null && _streams.Video.Contains(stream.Index);
            var inMain = Mode != SaveMode.Trim && stream.Index == media.PrimaryVideoStream?.Index;
            if (!inTrim && !inMain)
            {
                continue;
            }

            // FFmpeg rotates the input before applying video filters.
            var swap = Math.Abs(stream.Rotation % 180) == 90;
            var width = swap ? stream.Height : stream.Width;
            var height = swap ? stream.Width : stream.Height;
            if (!crop.Fits(width.GetValueOrDefault(), height.GetValueOrDefault()))
            {
                throw new InvalidOperationException("Choose a crop area inside the recording.");
            }
        }
    }
}
