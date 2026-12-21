using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ClipChopper.Configuration;
using ClipChopper.Domain;
using ClipChopper.Logging;
using FFMpegCore;
using FFMpegCore.Exceptions;

namespace ClipChopper.Editing;

public enum ExportStage { Trimming, Encoding }

public readonly record struct ExportProgress(ExportStage Stage, double? Percent);

public sealed record ExportResult(string? TrimPath, string? SharePath, string? HistoryWarning)
{
    public string? Error { get; init; }
    public VideoEncoder? UnavailableEncoder { get; init; }
    public bool Cancelled { get; init; }
}

public sealed record ExportPreview(
    SaveMode Mode, EncodingRange Range, VideoSettings Video, AudioSelection Audio, CropRegion? Crop,
    string? TrimPath, string? SharePath, long? TrimBytes, long? ShareBytes,
    bool UsedCreationTime, string Commands, string? Warning, int AudioTrackCount, string? MixFormat);

public sealed class ClipExport
{
    private readonly VideoFile _source;
    private readonly AdvancedSaveSettings _settings;
    private readonly EncoderCheck _encoders;
    private readonly OperationLog _log;
    private readonly bool _crop;
    // A preview can describe the actual FFmpeg destinations without creating either file.
    private readonly string _firstToken = Path.GetRandomFileName();
    private readonly string _secondToken = Path.GetRandomFileName();

    public ClipExport(VideoFile source, AdvancedSaveSettings settings, bool crop, EncoderCheck encoders, OperationLog log)
    {
        ArgumentNullException.ThrowIfNull(log);
        _source = source;
        _settings = settings;
        _encoders = encoders;
        _log = log;
        _crop = crop;
    }

    public SaveMode Mode => _settings.Mode;

    public bool RequiresCropEncoder => _crop && Mode != SaveMode.ShareOnly;

    private VideoExtension InitialType => Mode == SaveMode.ShareOnly
        ? _settings.ShareExtension
        : _settings.OutputExtension ?? _source.Extension;

    public IEnumerable<VideoExtension> FileTypes =>
        VideoExtension.All.OrderByDescending(extension => extension == InitialType);

    public string SuggestedName
    {
        get
        {
            var naming = _settings.Naming;
            var template = Mode == SaveMode.ShareOnly ? naming.ShareTemplate : naming.TrimTemplate;
            return OutputName.Render(template, _source.Name, _source.File.CreationTime).FileName(InitialType, naming.Suffix, index: 0);
        }
    }

    public bool Matches(VideoFile source, AdvancedSaveSettings settings, bool crop) =>
        _source == source && _settings == settings && _crop == crop;

    public async Task<VideoEncoder?> UnavailableEncoderAsync()
    {
        if (!_crop && Mode == SaveMode.Trim)
        {
            return null;
        }

        var available = await _encoders.Current;
        if (RequiresCropEncoder && !available.Contains(EditorDefaults.CropEncoder.Name))
        {
            return EditorDefaults.CropEncoder;
        }

        return Mode != SaveMode.Trim && !available.Contains(_settings.Video.Encoder.Name) ? _settings.Video.Encoder : null;
    }

    private OutputPlan Plan(EncodingRange range, CropRegion? crop, PickedFile? pickedFile)
    {
        if (range.Stop <= range.Start)
        {
            throw new InvalidOperationException("The end mark must be after the start mark.");
        }

        if (range.Start < TimeSpan.Zero || range.Stop > range.Duration)
        {
            throw new InvalidOperationException("Both marks must fit within the video.");
        }

        if (_crop && (crop == null || !crop.HasPixels))
        {
            throw new InvalidOperationException("Choose a crop area before saving.");
        }

        return OutputPlan.Create(_source, _settings, Mode, pickedFile, _firstToken, _secondToken);
    }

    private sealed record CheckedStreams(IMediaAnalysis Media, int[] Trim, ShareInput? Share);

    private async Task<CheckedStreams> InspectAsync(OutputPlan plan, ClipStreams streams, CancellationToken cancellationToken)
    {
        var media = await FFProbe.AnalyseAsync(_source.File.FullName, cancellationToken: cancellationToken);
        var trim = Mode == SaveMode.ShareOnly ? [] : streams.ForTrim(plan.First.Extension, media, _crop);
        var share = Mode == SaveMode.ShareOnly ? plan.First : plan.Second;
        var input = share == null ? null : ShareInput.FromRecording(media, _settings, share.Extension, _encoders.AudioEncoders);
        return new CheckedStreams(media, trim, input);
    }

    public async Task<ExportPreview> PreviewAsync(EncodingRange range, ClipStreams streams, CropRegion? crop)
    {
        crop = _crop ? crop : null;
        var plan = Plan(range, crop, null);
        if (await UnavailableEncoderAsync() is { } missing)
        {
            throw new InvalidOperationException($"The encoder {missing.Name} is unavailable. Check the Video tab.");
        }

        var input = await InspectAsync(plan, streams, CancellationToken.None);
        var details = ExportDetails.Describe(_source, _settings, range, input.Media, input.Trim, input.Share, crop, plan);
        var trim = Mode == SaveMode.ShareOnly ? null : plan.First;
        var share = Mode == SaveMode.ShareOnly ? plan.First : plan.Second;
        return new ExportPreview(
            Mode,
            range,
            _settings.Video,
            _settings.Audio,
            crop,
            trim?.FullPath,
            share?.FullPath,
            details.TrimBytes,
            details.ShareBytes,
            plan.UsedCreationTime,
            details.Commands,
            details.Warning,
            input.Media.AudioStreams.Count,
            share == null ? null : new ContainerRules(share.Extension).MixFormat
        );
    }

    public async Task<ExportResult> SaveAsync(
        EncodingRange range,
        ClipStreams streams,
        CropRegion? crop,
        PickedFile? pickedFile,
        IProgress<ExportProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        string? trim = null;
        string? historyWarning = null;
        var save = Guid.NewGuid();
        var stage = Mode == SaveMode.ShareOnly ? Operation.ShareCopy : Operation.Trim;
        _log.Started(stage, save);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            crop = _crop ? crop : null;
            var plan = Plan(range, crop, pickedFile);

            if (await UnavailableEncoderAsync().WaitAsync(cancellationToken) is { } missing)
            {
                _log.Failed(stage, FailureReason.EncoderUnavailable, save);
                return new ExportResult(trim, null, historyWarning) { UnavailableEncoder = missing };
            }

            var input = await InspectAsync(plan, streams, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            using var output = new PendingOutput(plan.First);
            if (Mode == SaveMode.ShareOnly)
            {
                await EncodeAsync(output, input.Share!);
                var outputPath = Publish(output, share: true);
                _log.Succeeded(stage, save);
                return new ExportResult(trim, outputPath, historyWarning);
            }

            await ClipTrimmer.TrimAsync(
                _source.File.FullName,
                output.TemporaryPath,
                range.Start,
                range.Stop,
                input.Trim,
                progress,
                crop,
                cancellationToken
            );
            trim = Publish(output, share: false);
            _log.Succeeded(stage, save);
            if (plan.Second == null)
            {
                return new ExportResult(trim, null, historyWarning);
            }

            stage = Operation.ShareCopy;
            _log.Started(stage, save);
            // A re-check can finish while FFmpeg writes the trim.
            if (!(await _encoders.Current.WaitAsync(cancellationToken)).Contains(_settings.Video.Encoder.Name))
            {
                _log.Failed(stage, FailureReason.EncoderUnavailable, save);
                return new ExportResult(trim, null, historyWarning) { UnavailableEncoder = _settings.Video.Encoder };
            }

            using var copy = new PendingOutput(plan.Second);
            await EncodeAsync(copy, input.Share!);
            var copyPath = Publish(copy, share: true);
            _log.Succeeded(stage, save);
            return new ExportResult(trim, copyPath, historyWarning);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _log.Cancelled(stage, save);
            return new ExportResult(trim, null, historyWarning) { Cancelled = true };
        }
        catch (Exception exception)
        {
            if (exception is ArgumentOutOfRangeException { ParamName: "sourceBitrate" })
            {
                _log.Failed(stage, FailureReason.UnknownBitrate, save, exception);
            }
            else
            {
                _log.Failed(stage, exception, save, (exception as FFMpegProcessException)?.Result.ExitCode);
            }
            var log = exception is FFMpegProcessException processError
                ? $"FFmpeg exit code {processError.Result.ExitCode}.{Environment.NewLine}" +
                    string.Join(Environment.NewLine, processError.Result.StandardError)
                : exception.Message;
            return new ExportResult(trim, null, historyWarning) { Error = log };
        }

        string Publish(PendingOutput output, bool share)
        {
            // Once the move starts, keep the finished file and complete its history entry.
            cancellationToken.ThrowIfCancellationRequested();
            var path = output.Publish();
            if (_settings.HistoryDirectory is { } folder)
            {
                historyWarning = SaveHistory.Append(folder, _source.File.FullName, range, path, share) ?? historyWarning;
            }

            return path;
        }

        Task EncodeAsync(PendingOutput output, ShareInput input)
        {
            return ShareEncoder.EncodeAsync(
                _source.File.FullName,
                output.TemporaryPath,
                _settings.Video,
                input,
                progress,
                range,
                crop,
                cancellationToken
            );
        }
    }
}
