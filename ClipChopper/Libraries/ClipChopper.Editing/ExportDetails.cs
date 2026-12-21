using System;
using System.Collections.Generic;
using System.Linq;
using ClipChopper.Configuration;
using ClipChopper.Domain;
using FFMpegCore;

namespace ClipChopper.Editing;

internal sealed record ExportDetailsResult(long? TrimBytes, long? ShareBytes, string Commands, string? Warning);

internal static class ExportDetails
{
    internal static ExportDetailsResult Describe(
        VideoFile source,
        AdvancedSaveSettings settings,
        EncodingRange range,
        IMediaAnalysis media,
        int[] trimStreams,
        ShareInput? input,
        CropRegion? crop,
        OutputPlan plan
    )
    {
        var commands = new List<string>();
        var warnings = new List<string>();
        var length = range.Stop - range.Start;
        long? trimBytes = null;
        long? shareBytes = null;
        var mode = settings.Mode;
        if (mode != SaveMode.ShareOnly)
        {
            var trim = ClipTrimmer.Build(
                source.File.FullName,
                plan.First.TemporaryPath,
                range.Start,
                range.Stop,
                trimStreams,
                crop
            );
            commands.Add(Command(trim));
            if (crop != null)
            {
                var tracks = media.AudioStreams.Where(track => trimStreams.Contains(track.Index));
                trimBytes = Estimate(length, EditorDefaults.CropBitrateKbps * 1000L, tracks, AudioMode.Copy, warnings);
            }
            else
            {
                trimBytes = (long)Math.Round(source.File.Length * (length / range.Duration));
            }
        }

        var shareFile = mode == SaveMode.ShareOnly ? plan.First : plan.Second;
        if (shareFile != null && input != null)
        {
            var bitrate = settings.Video.BitrateKbps * 1000L ?? input.VideoBitrate;
            if (bitrate is > 0)
            {
                var share = ShareEncoder.Build(
                    source.File.FullName,
                    shareFile.TemporaryPath,
                    input,
                    settings.Video,
                    range,
                    crop
                );
                commands.Add(Command(share));
                var tracks = media.AudioStreams.Where(track => settings.Audio.Includes(track.Index));
                if (settings.Audio.Mode == AudioMode.Mix && tracks.Any() && input.Container == VideoExtension.WebM)
                {
                    warnings.Add("The mix converts audio to Opus. The size estimate excludes the mix.");
                    shareBytes = Estimate(length, bitrate.Value, [], AudioMode.Copy, warnings);
                }
                else
                {
                    shareBytes = Estimate(length, bitrate.Value, tracks, settings.Audio.Mode, warnings);
                }
            }
            else
            {
                warnings.Add("The video bitrate is unknown. Choose a bitrate to see the compression command and size.");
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
        if (audio.Length > 0 && mode == AudioMode.Mix)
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
