using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ClipChopper.Compression;
using ClipChopper.Domain;
using FFMpegCore;

namespace ClipChopper.Editing;

public readonly record struct EncodingRange(TimeSpan Start, TimeSpan Stop, TimeSpan Duration)
{
    public static EncodingRange FromSelection(FragmentSelection selection) => new(
        TimeSpan.FromTicks(selection.Start), TimeSpan.FromTicks(selection.Stop), TimeSpan.FromTicks(selection.Duration));
}

internal sealed record ShareInput(int VideoIndex, long? VideoBitrate, IReadOnlyList<int> AudioIndices)
{
    internal static ShareInput FromRecording(IMediaAnalysis media)
    {
        var video = media.PrimaryVideoStream ?? throw new InvalidOperationException("The source has no video stream.");
        return new ShareInput(video.Index, video.BitRate, media.AudioStreams.Select(stream => stream.Index).ToArray());
    }

    internal ShareInput InTrim(ClipStreams streams)
    {
        var video = streams.Video.ToList().IndexOf(VideoIndex);
        if (video < 0)
        {
            throw new InvalidOperationException("The selected video stream is missing from the trim.");
        }

        var audio = Enumerable.Range(streams.Video.Count, streams.Audio.Count).ToArray();
        return new ShareInput(video, null, audio);
    }
}

internal static class ShareEncoder
{
    public static async Task EncodeAsync(
        string source,
        string destination,
        VideoSettings profile,
        AudioSelection audio,
        IProgress<ExportProgress>? progress,
        EncodingRange? range,
        CropRegion? crop,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        progress?.Report(new ExportProgress(ExportStage.Encoding, null));
        var media = await FFProbe.AnalyseAsync(source, cancellationToken: cancellationToken);
        var duration = range is { } interval ? interval.Stop - interval.Start : media.Duration;
        var arguments = Build(source, destination, ShareInput.FromRecording(media), profile, audio, range, crop);
        if (progress != null)
        {
            arguments = arguments.NotifyOnPercentageProgress(
                value => progress.Report(new ExportProgress(ExportStage.Encoding, value)),
                duration
            );
        }
        await arguments.ProcessAsynchronously(throwOnError: true, cancellationToken: cancellationToken);
    }

    internal static FFMpegArgumentProcessor Build(
        string source,
        string destination,
        ShareInput input,
        VideoSettings profile,
        AudioSelection audio,
        EncodingRange? range,
        CropRegion? crop
    )
    {
        // A finished trim already contains the crop and any tone mapping.
        var sourceCrop = range == null ? null : crop;
        var videoOptions = VideoArguments.Build(profile, input.VideoBitrate, sourceCrop);
        var audioOptions = AudioArguments.Build(audio, input.AudioIndices);
        return FFMpegArguments
            .FromFileInput(source, verifyExists: false, options =>
            {
                if (sourceCrop is { IsBt2020: true })
                {
                    ClipTrimmer.ConfigureOpenCl(options);
                }
                if (range is { } marks)
                {
                    options.WithStartTime(marks.Start).WithStopTime(marks.Stop);
                }
            })
            .OutputToFile(destination, true, options => options
                .WithCustomArgument($"-map 0:{input.VideoIndex}")
                .WithCustomArgument(videoOptions)
                .WithCustomArgument(audioOptions)
            );
    }
}
