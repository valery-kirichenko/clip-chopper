using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ClipChopper.Configuration;
using ClipChopper.Domain;
using FFMpegCore.Exceptions;

namespace ClipChopper.Editing
{
    public enum ExportStage { Trimming, Encoding }

    public sealed record ExportResult(
        string? TrimPath = null,
        string? SharePath = null,
        string? Error = null,
        string? UnavailableEncoder = null);

    public sealed class ClipExport
    {
        private readonly VideoFile _source;
        private readonly AdvancedSaveSettings _settings;
        private readonly EncoderCheck _encoders;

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

        public string SuggestedName => Mode == SaveMode.ShareOnly
            ? PendingOutput.SharePath(_source.Name)
            : "Chopped " + (InitialType == _source.Extension ? _source.Name : Path.ChangeExtension(_source.Name, InitialType.Suffix));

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

        private readonly record struct OutputDestination(string Path, VideoExtension Extension);

        private OutputDestination Destination(string? pickedPath)
        {
            if (pickedPath != null)
            {
                var extension = VideoExtension.FromSuffix(Path.GetExtension(pickedPath))
                    ?? throw new InvalidOperationException("Choose a supported video file type.");
                if (Mode == SaveMode.ShareOnly && extension != VideoExtension.Mp4)
                {
                    throw new InvalidOperationException("Choose an MP4 file for the compressed video.");
                }

                return new OutputDestination(pickedPath, extension);
            }

            var folder = _settings.OutputFolder ?? _source.File.DirectoryName
                ?? throw new InvalidOperationException("Choose an output folder in Advanced Save.");
            var name = Mode == SaveMode.ShareOnly
                ? PendingOutput.SharePath(_source.Name)
                : "Trimmed " + Path.ChangeExtension(_source.Name, _settings.OutputExtension?.Suffix ?? _source.File.Extension);
            return new OutputDestination(Path.Combine(folder, name), InitialType);
        }

        public async Task<ExportResult> SaveAsync(
            EncodingRange range,
            ClipStreams streams,
            CropRegion? crop,
            string? pickedPath,
            Action<ExportStage, double?> progress)
        {
            string? trim = null;
            try
            {
                var (path, extension) = Destination(pickedPath);
                var source = _source.File.FullName;
                if (string.Equals(source, Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException("Choose a different file from the source recording.");
                }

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

                if (await UnavailableEncoderAsync() is { } missing)
                {
                    return new ExportResult(UnavailableEncoder: missing);
                }

                using var output = new PendingOutput(path, extension);
                if (Mode == SaveMode.ShareOnly)
                {
                    await EncodeAsync(source, output, _settings.Audio, range);
                    return new ExportResult(SharePath: Publish(output));
                }

                await ClipTrimmer.TrimAsync(source, output.TemporaryPath, range.Start, range.Stop,
                    streams.ForTrim(extension), value => progress(ExportStage.Trimming, value),
                    Mode == SaveMode.Crop ? crop : null);
                trim = Publish(output);
                if (Mode is SaveMode.Trim or SaveMode.Crop)
                {
                    return new ExportResult(TrimPath: trim);
                }

                // A re-check can finish while FFmpeg writes the trim.
                if (await UnavailableEncoderAsync() is { } unavailable)
                {
                    return new ExportResult(TrimPath: trim, UnavailableEncoder: unavailable);
                }

                using var copy = new PendingOutput(trim, VideoExtension.Mp4);
                if (Mode == SaveMode.ShareFromTrim)
                {
                    await EncodeAsync(trim, copy, streams.AudioInTrim(_settings.Audio), null);
                }
                else
                {
                    await EncodeAsync(source, copy, _settings.Audio, range);
                }

                return new ExportResult(trim, copy.PublishShare());

                string Publish(PendingOutput file)
                {
                    if (pickedPath == null)
                    {
                        return file.PublishQuick();
                    }

                    file.PublishPicked();
                    return pickedPath;
                }
            }
            catch (Exception exception)
            {
                var log = exception is FFMpegProcessException processError
                    ? $"FFmpeg exit code {processError.Result.ExitCode}.{Environment.NewLine}" +
                        string.Join(Environment.NewLine, processError.Result.StandardError)
                    : exception.Message;
                return new ExportResult(TrimPath: trim, Error: log);
            }

            Task EncodeAsync(string input, PendingOutput output, AudioSelection audio, EncodingRange? marks)
            {
                progress(ExportStage.Encoding, null);
                return ShareEncoder.EncodeAsync(input, output.TemporaryPath, _settings.Video, audio,
                    value => progress(ExportStage.Encoding, value), marks);
            }
        }
    }
}
