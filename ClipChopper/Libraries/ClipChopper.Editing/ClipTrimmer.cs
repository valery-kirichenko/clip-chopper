using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using ClipChopper.Configuration;
using FFMpegCore;
using FFMpegCore.Enums;

namespace ClipChopper.Editing
{
    public sealed record CropRegion(double Width, double Height, double X, double Y, bool IsBt2020)
    {
        internal bool HasPixels => Math.Round(Width) > 0 && Math.Round(Height) > 0;
    }

    internal static class ClipTrimmer
    {
        public static async Task TrimAsync(
            string source,
            string destination,
            TimeSpan start,
            TimeSpan stop,
            IEnumerable<int> streams,
            Action<double> progress,
            CropRegion? crop
        )
        {
            var arguments = Build(source, destination, start, stop, streams, crop).NotifyOnPercentageProgress(progress, stop - start);
            Debug.WriteLine(arguments.Arguments);
            await arguments.ProcessAsynchronously(throwOnError: true);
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
                    if (crop == null)
                    {
                        options.WithVideoCodec(EditorDefaults.CopyCodec);
                    }
                    else
                    {
                        ConfigureCrop(options, crop);
                    }

                    options.WithAudioCodec(EditorDefaults.CopyCodec).WithMap(0, StreamType.All, streams);
                });
        }

        private static void ConfigureCrop(FFMpegOutputOptions options, CropRegion area)
        {
            options
                .WithVideoCodec(EditorDefaults.CropEncoder)
                .WithCustomArgument($"-preset {EditorDefaults.CropPreset}")
                .WithVideoBitrate(EditorDefaults.CropBitrateKbps)
                .WithVideoFilters(filterOptions =>
                {
                    filterOptions.WithFilter(
                        new CropArgument(
                            (int)Math.Round(area.Width),
                            (int)Math.Round(area.Height),
                            (int)Math.Round(area.X),
                            (int)Math.Round(area.Y)
                        )
                    );
                    if (area.IsBt2020)
                    {
                        filterOptions.WithFilter(new FormatArgument());
                        filterOptions.WithFilter(new HwUploadArgument());
                        filterOptions.WithFilter(new ToneMapOpenCLArgument(tonemap: "hable", desat: 0, range: "pc", format: EditorDefaults.ToneMapFormat));
                        filterOptions.WithFilter(new HwDownloadArgument());
                        filterOptions.WithFilter(new FormatArgument(EditorDefaults.ToneMapFormat));
                    }
                });
        }
    }
}
