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
    private readonly PlannedFile? _share;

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
        _share = settings.Mode == SaveMode.ShareOnly ? files.First : files.Second;
        UsedCreationTime = files.UsedCreationTime;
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
    internal bool UsedCreationTime { get; }
    internal string? FolderToCreate { get; }
    internal SaveMode Mode => _settings.Mode;
    internal VideoSettings Video => Crop != null && !_settings.Video.Reencode && _share != null
        ? new VideoSettings(true, EditorDefaults.CropEncoder)
        {
            Preset = EditorDefaults.CropPreset,
            BitrateKbps = EditorDefaults.CropBitrateKbps,
        }
        : _settings.Video with { };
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
        var trimStreams = Mode == SaveMode.TrimAndShare
            ? _streams with { Audio = media.AudioStreams.Select(track => track.Index).ToArray() }
            : _streams;
        var trim = Trim == null ? [] : trimStreams.ForTrim(Trim.Extension, media, Crop != null);
        var share = _share == null || DuplicatesTrim(media, trim)
            ? null
            : new PlannedShare(_share, ShareInput.FromRecording(media, Video, Audio, _share.Extension, audioEncoders));
        return new ExportPlan(this, media, Array.AsReadOnly(trim), share);
    }

    private bool DuplicatesTrim(IMediaAnalysis media, int[] trim)
    {
        if (Trim == null || _settings.Video.Reencode || Trim.Extension != _share?.Extension ||
            media.PrimaryVideoStream is not { } video)
        {
            return false;
        }

        // The extra trim can also carry subtitles, other video streams or camera data.
        var audio = media.AudioStreams.Select(track => track.Index);
        if (!trim.SequenceEqual(audio.Prepend(video.Index)))
        {
            return false;
        }

        if (media.AudioStreams.Count == 0)
        {
            return Audio.StreamIndices is not { Count: > 0 };
        }

        return Audio.Mode == AudioMode.Selected && Audio.StreamIndices != null &&
            Audio.StreamIndices.ToHashSet().SetEquals(audio);
    }
}
