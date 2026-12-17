using System;
using System.Linq;
using System.Threading.Tasks;
using ClipChopper.Compression;
using ClipChopper.Domain;
using FFMpegCore;

namespace ClipChopper.WinUIApp
{
    internal sealed record EncodingRange(TimeSpan Start, TimeSpan Stop);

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
            var duration = range == null ? media.Duration : range.Stop - range.Start;
            await FFMpegArguments
                .FromFileInput(source, false, options =>
                {
                    if (range != null)
                    {
                        options.WithStartTime(range.Start).WithStopTime(range.Stop);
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
