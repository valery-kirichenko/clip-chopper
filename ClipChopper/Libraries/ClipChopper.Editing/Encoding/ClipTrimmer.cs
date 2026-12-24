using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using ClipChopper.Compression.Arguments;
using ClipChopper.Configuration;
using ClipChopper.Domain.Selection;
using ClipChopper.Editing.Publication;
using FFMpegCore;
using FFMpegCore.Enums;

namespace ClipChopper.Editing.Encoding;

internal static class ClipTrimmer
{
    public static async Task TrimAsync(
        string source,
        PendingOutput destination,
        TimeSpan start,
        TimeSpan stop,
        IEnumerable<int> streams,
        IProgress<ExportProgress>? progress,
        CropRegion? crop,
        CancellationToken cancellationToken
    )
    {
        var arguments = Build(source, destination.TemporaryPath, start, stop, streams, crop);
        if (progress != null)
        {
            var trim = new ExportProgress(ExportStage.Trimming, null) { FileName = destination.FileName };
            progress.Report(trim);
            cancellationToken.ThrowIfCancellationRequested();
            arguments = arguments.NotifyOnPercentageProgress(
                value => progress.Report(trim with { Percent = value }),
                stop - start
            );
        }
        Debug.WriteLine(arguments.Arguments);
        destination.VerifyIdentity();
        await arguments.ProcessAsynchronously(throwOnError: true, cancellationToken: cancellationToken);
    }

    internal static FFMpegArgumentProcessor Build(
        string source,
        string destination,
        TimeSpan start,
        TimeSpan stop,
        IEnumerable<int> streams,
        CropRegion? crop
    )
    {
        return FFMpegArguments
            .FromFileInput(source, verifyExists: false, options =>
            {
                if (crop != null)
                {
                    options.WithHardwareAcceleration();
                    ConfigureOpenCl(options);
                }

                options.WithStartTime(start).WithStopTime(stop);
            })
            .OutputToFile(destination, true, options =>
            {
                options.WithMapMetadata(0);
                if (crop == null)
                {
                    options.WithVideoCodec(EditorDefaults.CopyCodec);
                }
                else
                {
                    ConfigureCrop(options, crop);
                }

                options.WithAudioCodec(EditorDefaults.CopyCodec)
                    .WithCustomArgument("-c:s copy -c:d copy")
                    .WithMap(0, StreamType.All, streams);
            });
    }

    private static void ConfigureCrop(FFMpegOutputOptions options, CropRegion area)
    {
        options
            .WithVideoCodec(EditorDefaults.CropEncoder.Name)
            .WithCustomArgument($"-preset {EditorDefaults.CropPreset}")
            .WithVideoBitrate(EditorDefaults.CropBitrateKbps)
            .WithCustomArgument($"-vf \"{string.Join(", ", VideoArguments.CropFilters(area))}\"");
    }

    internal static void ConfigureOpenCl(FFMpegInputOptions options)
    {
        options
            .WithCustomArgument("-init_hw_device opencl=ocl")
            .WithCustomArgument("-filter_hw_device ocl")
            .WithCustomArgument("-extra_hw_frames 3");
    }
}
