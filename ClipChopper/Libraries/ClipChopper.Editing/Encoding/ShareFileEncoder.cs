using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using ClipChopper.Compression.Arguments;
using ClipChopper.Compression.TargetSize;
using ClipChopper.Domain;
using ClipChopper.Domain.Selection;
using ClipChopper.Editing.Planning;
using ClipChopper.Editing.Publication;
using FFMpegCore;

namespace ClipChopper.Editing.Encoding;

internal sealed class ShareFileEncoder(
    ExportRequest request,
    PlannedShare share,
    string? savedTrim,
    IProgress<ExportProgress>? progress
) : ITargetSizePassEncoder<ProtectedOutput>
{
    public Task<PendingOutput> EncodeAsync(CancellationToken cancellationToken)
        => EncodeFileAsync(null, cancellationToken);

    public async Task<ProtectedOutput> EncodeAsync(TargetSizePass pass, CancellationToken cancellationToken = default)
    {
        var output = await EncodeFileAsync(pass, cancellationToken);
        try
        {
            var file = new ProtectedOutput(output);
            var media = await FFProbe.AnalyseAsync(output.TemporaryPath, cancellationToken: cancellationToken);
            if (media.PrimaryVideoStream == null)
            {
                throw new InvalidDataException("The encoded file has no video stream.");
            }
            return file;
        }
        catch
        {
            output.Dispose();
            throw;
        }
    }

    private async Task<PendingOutput> EncodeFileAsync(TargetSizePass? pass, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var file = share.File;
        if (pass is { Number: > 1 })
        {
            var name = Path.GetRandomFileName() + file.Extension.Suffix;
            file = file with { TemporaryPath = Path.Combine(Path.GetDirectoryName(file.FullPath)!, name) };
        }

        var folder = request.Trim == null ? request.FolderToCreate : null;
        var candidate = new PendingOutput(file, folder, verifyIdentity: pass != null);
        try
        {
            var start = new ExportProgress(ExportStage.Encoding, null)
            {
                Attempt = pass?.Number ?? 1,
                FileName = candidate.FileName,
                SavedTrim = savedTrim,
            };
            progress?.Report(start);
            token.ThrowIfCancellationRequested();
            var profile = request.Video;
            if (pass is { } current)
            {
                profile.BitrateKbps = current.VideoKbps;
            }

            var range = request.Range;
            var arguments = Build(request.Source, candidate.TemporaryPath, share.Input, profile, range, request.Crop);
            if (progress != null)
            {
                arguments = arguments.NotifyOnPercentageProgress(
                    value => progress.Report(start with { Percent = value }),
                    range.Stop - range.Start
                );
            }
            candidate.VerifyIdentity();
            await arguments.ProcessAsynchronously(throwOnError: true, cancellationToken: token);
            return candidate;
        }
        catch
        {
            candidate.Dispose();
            throw;
        }
    }

    public static FFMpegArgumentProcessor Build(
        string source,
        string destination,
        ShareInput input,
        VideoSettings profile,
        EncodingRange range,
        CropRegion? crop
    )
    {
        var videoOptions = VideoArguments.Build(profile, input.VideoBitrate, crop, input.Container);
        return FFMpegArguments
            .FromFileInput(source, verifyExists: false, options =>
            {
                if (crop is { IsBt2020: true })
                {
                    ClipTrimmer.ConfigureOpenCl(options);
                }
                options.WithStartTime(range.Start).WithStopTime(range.Stop);
            })
            .OutputToFile(destination, true, options => options
                .WithCustomArgument($"-map 0:{input.VideoIndex}")
                .WithCustomArgument(videoOptions)
                .WithCustomArgument(input.AudioOptions)
            );
    }
}
