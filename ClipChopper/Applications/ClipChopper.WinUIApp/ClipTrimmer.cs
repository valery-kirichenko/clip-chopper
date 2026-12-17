using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using ClipChopper.Configuration;
using FFMpegCore;
using FFMpegCore.Enums;

namespace ClipChopper.WinUIApp
{
    internal static class ClipTrimmer
    {
        public static async Task TrimAsync(
            string source,
            string destination,
            TimeSpan start,
            TimeSpan stop,
            IEnumerable<int> streams,
            Action<double> progress,
            Action<FFMpegOutputOptions>? configureCrop = null
        )
        {
            var arguments = FFMpegArguments
                .FromFileInput(source, false, options =>
                {
                    if (configureCrop != null)
                    {
                        options
                            .WithHardwareAcceleration()
                            .WithCustomArgument("-init_hw_device opencl=ocl")
                            .WithCustomArgument("-filter_hw_device ocl")
                            .WithCustomArgument("-extra_hw_frames 3");
                    }

                    options.WithStartTime(start).WithStopTime(stop);
                })
                .OutputToFile(destination, true, options =>
                {
                    options.WithMapMetadata(0);
                    if (configureCrop == null)
                    {
                        options.WithVideoCodec(EditorDefaults.CopyCodec);
                    }
                    else
                    {
                        configureCrop(options);
                    }

                    options.WithAudioCodec(EditorDefaults.CopyCodec).WithMap(0, StreamType.All, streams);
                })
                .NotifyOnPercentageProgress(progress, stop - start);
            Debug.WriteLine(arguments.Arguments);
            await arguments.ProcessAsynchronously(throwOnError: true);
        }
    }
}
