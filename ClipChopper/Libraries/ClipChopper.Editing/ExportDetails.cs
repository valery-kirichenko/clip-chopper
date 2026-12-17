using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ClipChopper.Configuration;
using ClipChopper.Domain;
using FFMpegCore;

namespace ClipChopper.Editing
{
    internal sealed record ExportDetailsResult(long? TrimBytes, long? ShareBytes, string Commands, string? Warning);

    internal static class ExportDetails
    {
        internal static async Task<ExportDetailsResult> DescribeAsync(
            VideoFile source,
            AdvancedSaveSettings settings,
            SaveMode mode,
            EncodingRange range,
            ClipStreams streams,
            CropRegion? crop,
            OutputPlan plan
        )
        {
            var commands = new List<string>();
            var warnings = new List<string>();
            var length = range.Stop - range.Start;
            long? trimBytes = null;
            long? shareBytes = null;
            if (mode != SaveMode.ShareOnly)
            {
                var trim = ClipTrimmer.Build(
                    source.File.FullName,
                    plan.First.TemporaryPath,
                    range.Start,
                    range.Stop,
                    streams.ForTrim(plan.First.Extension),
                    mode == SaveMode.Crop ? crop : null
                );
                commands.Add(Command(trim));
                if (mode == SaveMode.Crop)
                {
                    var media = await FFProbe.AnalyseAsync(source.File.FullName);
                    var tracks = media.AudioStreams.Where(track => streams.Audio.Contains(track.Index));
                    trimBytes = Estimate(length, EditorDefaults.CropBitrateKbps * 1000L, tracks, AudioMode.Copy, warnings);
                }
                else
                {
                    trimBytes = (long)Math.Round(source.File.Length * (length / range.Duration));
                }
            }

            var shareFile = mode == SaveMode.ShareOnly ? plan.First : plan.Second;
            if (shareFile != null)
            {
                var media = await FFProbe.AnalyseAsync(source.File.FullName);
                var input = ShareInput.FromRecording(media);
                var fromTrim = mode == SaveMode.ShareFromTrim;
                if (fromTrim)
                {
                    input = input.InTrim(streams);
                    warnings.Add("The trim can start at an earlier keyframe. The final duration and bitrate may differ.");
                }

                var bitrate = settings.Video.BitrateKbps * 1000L ?? input.VideoBitrate;
                if (bitrate is > 0)
                {
                    var share = ShareEncoder.Build(
                        fromTrim ? plan.First.FullPath : source.File.FullName,
                        shareFile.TemporaryPath,
                        input,
                        settings.Video,
                        fromTrim ? streams.AudioInTrim(settings.Audio) : settings.Audio,
                        fromTrim ? null : range
                    );
                    commands.Add(Command(share));
                    var tracks = media.AudioStreams.Where(track =>
                        (!fromTrim || streams.Audio.Contains(track.Index)) &&
                        (settings.Audio.Mode != AudioMode.Selected || settings.Audio.StreamIndices.Contains(track.Index)));
                    shareBytes = Estimate(length, bitrate.Value, tracks, settings.Audio.Mode, warnings);
                }
                else
                {
                    warnings.Add(fromTrim
                        ? "The bitrate is unknown until the trim exists. Choose a fixed bitrate to preview the MP4 command and size."
                        : "The video bitrate is unknown. Choose a bitrate to see the MP4 command and size.");
                }
            }

            return new ExportDetailsResult(
                trimBytes,
                shareBytes,
                string.Join(Environment.NewLine, commands),
                warnings.Count == 0 ? null : string.Join(" ", warnings)
            );
        }

        private static string Command(FFMpegArgumentProcessor processor)
        {
            var options = GlobalFFOptions.Current;
            var log = options.LogLevel is { } level ? $" -v {level.ToString().ToLowerInvariant()}" : "";
            // FFMpegCore appends the log level and progress flag only at launch.
            return $"\"{GlobalFFOptions.GetFFMpegBinaryPath(options)}\" {processor.Arguments}{log} -stats";
        }

        private static long Estimate(
            TimeSpan duration,
            long videoBitrate,
            IEnumerable<AudioStream> tracks,
            AudioMode mode,
            List<string> warnings
        )
        {
            var audio = tracks.ToArray();
            var rate = (double)videoBitrate;
            if (mode == AudioMode.Mix && audio.Length > 0)
            {
                // FFmpeg's native AAC encoder uses one rate per channel element (aacenc.c).
                var channels = audio[0].Channels;
                if (channels is 1 or 2 && audio.All(track => track.Channels == channels))
                {
                    rate += channels == 1 ? 69_000 : 128_000;
                }
                else
                {
                    warnings.Add("The size estimate excludes the AAC mix for this channel layout.");
                }
            }
            else
            {
                if (audio.Any(track => track.BitRate is not > 0))
                {
                    warnings.Add("The size estimate excludes audio tracks with unknown bitrates.");
                }
                rate += audio.Where(track => track.BitRate > 0).Sum(track => (double)track.BitRate.GetValueOrDefault());
            }

            return (long)Math.Round(rate * duration.TotalSeconds / 8);
        }
    }
}
