using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ClipChopper.Configuration;
using ClipChopper.Domain.Media;
using ClipChopper.Domain.Selection;
using ClipChopper.Editing.Encoding;
using FFMpegCore;

namespace ClipChopper.Editing.Planning;

internal sealed record ExportDetailsResult(long? TrimBytes, long? ShareBytes, string Commands, string? Warning);

internal static class ExportDetails
{
    internal static ExportDetailsResult Describe(ExportPlan plan)
    {
        var request = plan.Request;
        var range = request.Range;
        var crop = request.Crop;
        var commands = new List<string>();
        var warnings = new List<string>();
        var length = range.Stop - range.Start;
        long? trimBytes = null;
        long? shareBytes = null;
        if (request.Trim is { } trimFile)
        {
            var trim = ClipTrimmer.Build(
                request.Source,
                trimFile.TemporaryPath,
                range.Start,
                range.Stop,
                plan.TrimStreams,
                crop
            );
            commands.Add(Command(trim));
            if (crop != null)
            {
                var tracks = plan.Media.AudioStreams.Where(track => plan.TrimStreams.Contains(track.Index));
                trimBytes = Estimate(length, EditorDefaults.CropBitrateKbps * 1000L, tracks, AudioMode.Copy, warnings);
            }
            else
            {
                trimBytes = (long)Math.Round(new FileInfo(request.Source).Length * (length / range.Duration));
            }
        }

        if (plan.Share is { } share)
        {
            var input = share.Input;
            var video = request.Video;
            var bitrate = (video.Reencode ? video.BitrateKbps * 1000L : null) ?? input.VideoBitrate;
            if (!video.Reencode)
            {
                warnings.Add("The copied video can start at the preceding keyframe.");
            }
            if (!video.Reencode || bitrate is > 0)
            {
                var command = ShareFileEncoder.Build(
                    request.Source,
                    share.File.TemporaryPath,
                    input,
                    video,
                    range,
                    crop
                );
                commands.Add(Command(command));
                var tracks = plan.Media.AudioStreams.Where(track => request.Audio.Includes(track.Index));
                if (bitrate is not > 0)
                {
                    warnings.Add("The source video bitrate is unknown. The file size is unavailable.");
                }
                else if (request.Audio.Mode == AudioMode.Mix && tracks.Any() && input.Container == VideoExtension.WebM)
                {
                    warnings.Add("The mix converts audio to Opus. The size estimate excludes the mix.");
                    shareBytes = Estimate(length, bitrate.Value, [], AudioMode.Copy, warnings);
                }
                else
                {
                    shareBytes = Estimate(length, bitrate.Value, tracks, request.Audio.Mode, warnings);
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
