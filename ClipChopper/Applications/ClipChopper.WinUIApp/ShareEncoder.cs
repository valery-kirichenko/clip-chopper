using System;
using System.Linq;
using System.Threading.Tasks;
using ClipChopper.Compression;
using ClipChopper.Domain;
using FFMpegCore;

namespace ClipChopper.WinUIApp
{
    internal static class ShareEncoder
    {
        public static async Task EncodeAsync(
            string source,
            string trimPath,
            TimeSpan start,
            TimeSpan stop,
            VideoSettings profile,
            AudioSelection audio,
            Action<double> progress
        )
        {
            var media = await FFProbe.AnalyseAsync(source);
            var video = media.PrimaryVideoStream ?? throw new InvalidOperationException("The source has no video stream.");
            var videoOptions = VideoArguments.Build(profile, video.BitRate);
            var audioOptions = AudioArguments.Build(audio, media.AudioStreams.Select(stream => stream.Index).ToArray());
            using var output = new PendingOutput(trimPath, ".mp4");
            await FFMpegArguments
                .FromFileInput(source, false, options => options.WithStartTime(start).WithStopTime(stop))
                .OutputToFile(output.TemporaryPath, true, options => options
                    .WithCustomArgument($"-map 0:{video.Index}")
                    .WithCustomArgument(videoOptions)
                    .WithCustomArgument(audioOptions)
                )
                .NotifyOnPercentageProgress(progress, stop - start)
                .ProcessAsynchronously(throwOnError: true);
            output.PublishShare();
        }
    }
}
