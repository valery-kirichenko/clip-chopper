using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ClipChopper.Configuration;
using ClipChopper.Domain;
using ClipChopper.Domain.Media;
using ClipChopper.Domain.Output;
using ClipChopper.Domain.Selection;
using ClipChopper.Editing.Encoding;
using ClipChopper.Editing.Planning;
using ClipChopper.Editing.Publication;
using ClipChopper.Logging;
using FFMpegCore;
using FFMpegCore.Exceptions;

namespace ClipChopper.Editing;

public enum ExportStage { Trimming, Encoding }

public readonly record struct ExportProgress(ExportStage Stage, double? Percent)
{
    public int Attempt { get; init; } = 1;
}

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

    public bool RequiresCropEncoder => _crop && (!_settings.Video.Reencode || Mode != SaveMode.ShareOnly);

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
        if (!_crop && !_settings.Video.Reencode && (Mode == SaveMode.Trim || _settings.Audio.Mode != AudioMode.Mix))
        {
            return null;
        }

        var available = await _encoders.Current;
        if (RequiresCropEncoder && !available.Contains(EditorDefaults.CropEncoder.Name))
        {
            return EditorDefaults.CropEncoder;
        }

        return _settings.Video.Reencode && !available.Contains(_settings.Video.Encoder.Name) ? _settings.Video.Encoder : null;
    }

    private ExportRequest Capture(EncodingRange range, ClipStreams streams, CropRegion? crop, PickedFile? pickedFile, bool targetSize)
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

        var settings = _settings;
        if (targetSize)
        {
            if (!settings.Video.Reencode)
            {
                throw new InvalidOperationException("Enable video re-encoding to use a target size.");
            }

            settings = settings with { Video = settings.Video with { Height = null, FrameRate = null, BitrateKbps = null } };
        }

        var files = OutputPlan.Create(_source, settings, Mode, pickedFile, _firstToken, _secondToken);
        return new ExportRequest(_source.File.FullName, settings, range, streams, _crop ? crop : null, files);
    }

    private async Task<ExportPlan> PlanAsync(ExportRequest request, CancellationToken cancellationToken)
    {
        var media = await FFProbe.AnalyseAsync(request.Source, cancellationToken: cancellationToken);
        return request.Resolve(media, _encoders.AudioEncoders);
    }

    public async Task<ExportPreview> PreviewAsync(EncodingRange range, ClipStreams streams, CropRegion? crop)
    {
        var request = Capture(range, streams, crop, null, targetSize: false);
        if (await UnavailableEncoderAsync() is { } missing)
        {
            throw new InvalidOperationException($"The encoder {missing.Name} is unavailable. Check the Video tab.");
        }

        var plan = await PlanAsync(request, CancellationToken.None);
        if (!request.MatchesMutableInputs(_settings, streams))
        {
            throw new InvalidOperationException("The selection changed. Refresh the preview.");
        }

        var details = ExportDetails.Describe(plan);
        return new ExportPreview(
            plan.Share == null ? SaveMode.Trim : request.Mode,
            request.Range,
            request.Video,
            request.Audio,
            request.Crop,
            request.Trim?.FullPath,
            plan.Share?.File.FullPath,
            details.TrimBytes,
            details.ShareBytes,
            request.UsedCreationTime,
            details.Commands,
            details.Warning,
            plan.Media.AudioStreams.Count,
            plan.Share == null ? null : new ContainerRules(plan.Share.File.Extension).MixFormat
        );
    }

    public Task<ExportResult> SaveAsync(
        EncodingRange range,
        ClipStreams streams,
        CropRegion? crop,
        PickedFile? pickedFile,
        IProgress<ExportProgress>? progress,
        CancellationToken cancellationToken = default)
        => SaveCoreAsync(range, streams, crop, pickedFile, null, progress, cancellationToken);

    /// <summary>
    /// Re-encode the main file at the source frame rate and cropped dimensions.
    /// The limit is in decimal MB. Check TargetSize on the result for an overshoot.
    /// </summary>
    public Task<ExportResult> SaveToSizeAsync(
        EncodingRange range,
        ClipStreams streams,
        CropRegion? crop,
        PickedFile? pickedFile,
        decimal megabytes,
        IProgress<ExportProgress>? progress,
        CancellationToken cancellationToken = default)
        => SaveCoreAsync(range, streams, crop, pickedFile, megabytes, progress, cancellationToken);

    private async Task<ExportResult> SaveCoreAsync(
        EncodingRange range,
        ClipStreams streams,
        CropRegion? crop,
        PickedFile? pickedFile,
        decimal? megabytes,
        IProgress<ExportProgress>? progress,
        CancellationToken cancellationToken)
    {
        string? trim = null;
        string? historyWarning = null;
        var save = Guid.NewGuid();
        var stage = Mode == SaveMode.ShareOnly ? Operation.ShareCopy : Operation.Trim;
        _log.Started(stage, save);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var request = Capture(range, streams, crop, pickedFile, targetSize: megabytes != null);

            if (await UnavailableEncoderAsync().WaitAsync(cancellationToken) is { } missing)
            {
                _log.Failed(stage, FailureReason.EncoderUnavailable, save);
                return new ExportResult(trim, null, historyWarning) { UnavailableEncoder = missing };
            }

            var plan = await PlanAsync(request, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            var main = plan.Share;
            if (megabytes is decimal limit && main != null)
            {
                main = main.ForTargetSize(limit, request, plan.Media);
            }

            var encoder = main == null ? null : new ShareEncoder(request, main, progress);
            if (request.Trim is { } trimFile)
            {
                using var output = new PendingOutput(trimFile, request.FolderToCreate, verifyIdentity: megabytes != null);
                await ClipTrimmer.TrimAsync(
                    request.Source,
                    output.TemporaryPath,
                    request.Range.Start,
                    request.Range.Stop,
                    plan.TrimStreams,
                    progress,
                    request.Crop,
                    cancellationToken
                );
                cancellationToken.ThrowIfCancellationRequested();
                trim = output.Publish();
                RecordHistory(request, trim, share: false);
                _log.Succeeded(stage, save);
            }

            if (encoder == null)
            {
                return new ExportResult(trim, null, historyWarning);
            }

            if (trim != null)
            {
                stage = Operation.ShareCopy;
                _log.Started(stage, save);
            }

            // The encoder list can change during the probe or the trim.
            var video = request.Video;
            if (video.Reencode && !(await _encoders.Current.WaitAsync(cancellationToken)).Contains(video.Encoder.Name))
            {
                _log.Failed(stage, FailureReason.EncoderUnavailable, save);
                return new ExportResult(trim, null, historyWarning) { UnavailableEncoder = video.Encoder };
            }

            var copy = await encoder.PublishAsync(cancellationToken);
            RecordHistory(request, copy.Path, share: true);
            _log.Succeeded(stage, save);
            return new ExportResult(trim, copy.Path, historyWarning) { TargetSize = copy.Size };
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

        void RecordHistory(ExportRequest request, string path, bool share)
        {
            // Once publication succeeds, complete the history entry even after cancellation.
            if (request.HistoryDirectory is { } folder)
            {
                historyWarning = SaveHistory.Append(folder, request.Source, request.Range, path, share) ?? historyWarning;
            }
        }
    }
}
