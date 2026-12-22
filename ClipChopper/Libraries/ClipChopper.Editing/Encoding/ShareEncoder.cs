using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ClipChopper.Compression.Arguments;
using ClipChopper.Domain;
using ClipChopper.Domain.Selection;
using FFMpegCore;

namespace ClipChopper.Editing.Encoding;

internal static class ShareEncoder
{
    public static async Task EncodeAsync(
        string source,
        string destination,
        VideoSettings profile,
        ShareInput input,
        IProgress<ExportProgress>? progress,
        EncodingRange range,
        CropRegion? crop,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        progress?.Report(new ExportProgress(ExportStage.Encoding, null));
        var arguments = Build(source, destination, input, profile, range, crop);
        if (progress != null)
        {
            arguments = arguments.NotifyOnPercentageProgress(
                value => progress.Report(new ExportProgress(ExportStage.Encoding, value)),
                range.Stop - range.Start
            );
        }
        await arguments.ProcessAsynchronously(throwOnError: true, cancellationToken: cancellationToken);
    }

    internal static FFMpegArgumentProcessor Build(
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
