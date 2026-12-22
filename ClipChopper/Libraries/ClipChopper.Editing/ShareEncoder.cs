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

internal sealed record ShareInput(int VideoIndex, long? VideoBitrate, VideoExtension Container, string AudioOptions)
{
    internal static ShareInput FromRecording(
        IMediaAnalysis media,
        AdvancedSaveSettings settings,
        VideoExtension container,
        IReadOnlySet<string> audioEncoders
    )
    {
        var video = media.PrimaryVideoStream ?? throw new InvalidOperationException("The source has no video stream.");
        var rules = new ContainerRules(container);
        rules.CheckEncoder(settings.Video.Encoder);
        if (!settings.Video.IsValid())
        {
            throw new InvalidOperationException("Choose a valid video profile on the Video tab.");
        }

        var audio = settings.Audio;
        var indices = media.AudioStreams.Select(stream => stream.Index).ToArray();
        var options = AudioArguments.Build(audio, indices, container);
        var selected = media.AudioStreams.Where(stream => audio.Includes(stream.Index));
        if (audio.Mode == AudioMode.Mix)
        {
            if (selected.Any() && !audioEncoders.Contains(rules.MixEncoder))
            {
                throw new InvalidOperationException(
                    $"The {rules.MixFormat} encoder {rules.MixEncoder} is unavailable. Choose compatible audio tracks to copy or another file type."
                );
            }
        }
        else
        {
            foreach (var track in selected)
            {
                rules.CheckAudioCopy(track.CodecName, canMix: true);
            }
        }
        return new ShareInput(video.Index, video.BitRate, container, options);
    }
}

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
