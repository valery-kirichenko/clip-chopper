using System;
using System.Linq;
using System.Threading.Tasks;
using ClipChopper.Compression;
using ClipChopper.Domain;
using FFMpegCore;

namespace ClipChopper.Editing
{
    public readonly record struct EncodingRange(TimeSpan Start, TimeSpan Stop, TimeSpan Duration)
    {
        public static EncodingRange FromSelection(FragmentSelection selection) => new(
            TimeSpan.FromTicks(selection.Start), TimeSpan.FromTicks(selection.Stop), TimeSpan.FromTicks(selection.Duration));
    }

    internal static class ShareEncoder
    {
        public static async Task EncodeAsync(
            string source,
            string destination,
            VideoSettings profile,
            AudioSelection audio,
            Action<double> progress,
            EncodingRange? range = null
        )
        {
            var media = await FFProbe.AnalyseAsync(source);
            var video = media.PrimaryVideoStream ?? throw new InvalidOperationException("The source has no video stream.");
            var videoOptions = VideoArguments.Build(profile, video.BitRate);
            var audioOptions = AudioArguments.Build(audio, media.AudioStreams.Select(stream => stream.Index).ToArray());
            var duration = range is { } interval ? interval.Stop - interval.Start : media.Duration;
            await FFMpegArguments
                .FromFileInput(source, false, options =>
                {
                    if (range is { } marks)
                    {
                        options.WithStartTime(marks.Start).WithStopTime(marks.Stop);
                    }
                })
                .OutputToFile(destination, true, options => options
                    .WithCustomArgument($"-map 0:{video.Index}")
                    .WithCustomArgument(videoOptions)
                    .WithCustomArgument(audioOptions)
                )
                .NotifyOnPercentageProgress(progress, duration)
                .ProcessAsynchronously(throwOnError: true);
        }
    }
}
