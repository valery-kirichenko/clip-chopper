using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ClipChopper.Configuration;
using ClipChopper.Domain;
using FFMpegCore.Exceptions;

namespace ClipChopper.Editing;

public enum ExportStage { Trimming, Encoding }

public sealed record ExportResult(
    string? TrimPath = null,
    string? SharePath = null,
    string? Error = null,
    string? UnavailableEncoder = null,
    string? HistoryWarning = null);

public sealed record ExportPreview(
    SaveMode Mode, EncodingRange Range, VideoSettings Video, AudioSelection Audio, CropRegion? Crop,
    string? TrimPath, string? SharePath, long? TrimBytes, long? ShareBytes,
    bool UsedCreationTime, string Commands, string? Warning);

public sealed class ClipExport
{
    private readonly VideoFile _source;
    private readonly AdvancedSaveSettings _settings;
    private readonly EncoderCheck _encoders;
    // A preview can describe the actual FFmpeg destinations without creating either file.
    private readonly string _firstToken = Path.GetRandomFileName();
    private readonly string _secondToken = Path.GetRandomFileName();

    public ClipExport(VideoFile source, AdvancedSaveSettings settings, bool crop, EncoderCheck encoders)
    {
        _source = source;
        _settings = settings;
        _encoders = encoders;
        Mode = settings.Mode(crop);
    }

    public SaveMode Mode { get; }

    private VideoExtension InitialType => Mode == SaveMode.ShareOnly
        ? VideoExtension.Mp4
        : _settings.OutputExtension ?? _source.Extension;

    public IEnumerable<VideoExtension> FileTypes => Mode == SaveMode.ShareOnly
        ? [VideoExtension.Mp4]
        : VideoExtension.All.OrderByDescending(extension => extension == InitialType);

    public string SuggestedName
    {
        get
        {
            var naming = _settings.Naming;
            var template = Mode == SaveMode.ShareOnly ? naming.ShareTemplate : naming.TrimTemplate;
            return OutputName.Render(template, _source.Name, _source.File.CreationTime).FileName(InitialType, naming.Suffix);
        }
    }

    public bool Matches(VideoFile source, AdvancedSaveSettings settings, bool crop) =>
        _source == source && _settings == settings && Mode == settings.Mode(crop);

    public async Task<string?> UnavailableEncoderAsync()
    {
        var encoder = Mode switch
        {
            SaveMode.Trim => null,
            SaveMode.Crop => EditorDefaults.CropEncoder,
            _ => _settings.Video.Encoder,
        };
        return encoder != null && !(await _encoders.Current).Contains(encoder) ? encoder : null;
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

        if (Mode == SaveMode.Crop && (crop == null || !crop.HasPixels))
        {
            throw new InvalidOperationException("Choose a crop area before saving.");
        }

        return OutputPlan.Create(_source, _settings, Mode, pickedFile, _firstToken, _secondToken);
    }

    public async Task<ExportPreview> PreviewAsync(EncodingRange range, ClipStreams streams, CropRegion? crop)
    {
        var plan = Plan(range, crop, null);
        if (await UnavailableEncoderAsync() is { } missing)
        {
            throw new InvalidOperationException($"The encoder {missing} is unavailable. Check the Video tab.");
        }

        var details = await ExportDetails.DescribeAsync(_source, _settings, Mode, range, streams, crop, plan);
        var trim = Mode == SaveMode.ShareOnly ? null : plan.First;
        var share = Mode == SaveMode.ShareOnly ? plan.First : plan.Second;
        return new ExportPreview(Mode, range, _settings.Video, _settings.Audio, crop,
            trim?.FullPath, share?.FullPath, details.TrimBytes, details.ShareBytes,
            plan.UsedCreationTime, details.Commands, details.Warning);
    }

    public async Task<ExportResult> SaveAsync(
        EncodingRange range,
        ClipStreams streams,
        CropRegion? crop,
        PickedFile? pickedFile,
        Action<ExportStage, double?>? progress = null)
    {
        string? trim = null;
        string? historyWarning = null;
        try
        {
            var plan = Plan(range, crop, pickedFile);
            var source = _source.File.FullName;

            if (await UnavailableEncoderAsync() is { } missing)
            {
                return new ExportResult(UnavailableEncoder: missing);
            }

            using var output = new PendingOutput(plan.First);
            if (Mode == SaveMode.ShareOnly)
            {
                await EncodeAsync(source, output, _settings.Audio, range);
                return Finish(share: Publish(output, share: true));
            }

            await ClipTrimmer.TrimAsync(
                source,
                output.TemporaryPath,
                range.Start,
                range.Stop,
                streams.ForTrim(plan.First.Extension),
                value => progress?.Invoke(ExportStage.Trimming, value),
                Mode == SaveMode.Crop ? crop : null
            );
            trim = Publish(output, share: false);
            if (plan.Second == null)
            {
                return Finish();
            }

            // A re-check can finish while FFmpeg writes the trim.
            if (await UnavailableEncoderAsync() is { } unavailable)
            {
                return Finish(unavailable: unavailable);
            }

            using var copy = new PendingOutput(plan.Second);
            if (Mode == SaveMode.ShareFromTrim)
            {
                await EncodeAsync(trim, copy, streams.AudioInTrim(_settings.Audio), null);
            }
            else
            {
                await EncodeAsync(source, copy, _settings.Audio, range);
            }

            return Finish(share: Publish(copy, share: true));
        }
        catch (Exception exception)
        {
            var log = exception is FFMpegProcessException processError
                ? $"FFmpeg exit code {processError.Result.ExitCode}.{Environment.NewLine}" +
                    string.Join(Environment.NewLine, processError.Result.StandardError)
                : exception.Message;
            return Finish(error: log);
        }

        ExportResult Finish(string? share = null, string? error = null, string? unavailable = null) =>
            new(trim, share, error, unavailable, historyWarning);

        string Publish(PendingOutput output, bool share)
        {
            var path = output.Publish();
            historyWarning = SaveHistory.Append(_source.File.FullName, range, path, share) ?? historyWarning;
            return path;
        }

        Task EncodeAsync(string input, PendingOutput output, AudioSelection audio, EncodingRange? marks)
        {
            progress?.Invoke(ExportStage.Encoding, null);
            return ShareEncoder.EncodeAsync(
                input,
                output.TemporaryPath,
                _settings.Video,
                audio,
                value => progress?.Invoke(ExportStage.Encoding, value),
                marks
            );
        }
    }
}
