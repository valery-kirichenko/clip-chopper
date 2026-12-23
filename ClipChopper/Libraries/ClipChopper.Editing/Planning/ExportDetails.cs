using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ClipChopper.Configuration;
using ClipChopper.Domain;
using ClipChopper.Domain.Media;
using ClipChopper.Domain.Selection;
using ClipChopper.Editing.Encoding;
using FFMpegCore;

namespace ClipChopper.Editing.Planning;

internal static class ExportDetails
{
    internal static ExportPreview Describe(ExportPlan plan)
    {
        var request = plan.Request;
        var range = request.Range;
        var crop = request.Crop;
        var video = request.Video;
        var commands = new List<string>();
        var warnings = new List<string>();
        var length = range.Stop - range.Start;
        long? trimBytes = null;
        long? shareBytes = null;
        if (range.Start > TimeSpan.Zero && crop == null)
        {
            if (plan.Share != null && !video.Reencode)
            {
                warnings.Add("Copied video can start at the preceding keyframe.");
            }
            else if (request.Trim != null)
            {
                warnings.Add("The trim can start at the preceding keyframe.");
            }
        }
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
                trimBytes = Include(Estimate(length, EditorDefaults.CropBitrateKbps * 1000L, tracks, mix: null));
            }
            else
            {
                trimBytes = (long)Math.Round(new FileInfo(request.Source).Length * (length / range.Duration));
            }
        }

        if (plan.Share is { } share)
        {
            var input = share.Input;
            if (share.Target is { } target)
            {
                video.BitrateKbps = target.Budget.VideoKbps;
            }
            var estimate = share.Target?.Estimate ?? EstimateMain(length, video, request.Audio, input.Container, plan.Media);
            if (!video.Reencode || estimate != null)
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
                if (estimate == null)
                {
                    warnings.Add("The source video bitrate is unknown. The file size is unavailable.");
                }
                else
                {
                    shareBytes = Include(estimate);
                }
            }
            else
            {
                warnings.Add("The video bitrate is unknown. Choose a bitrate to see the compression command and size.");
            }
        }

        // Audio labels count audio tracks from one, independently of video and subtitle stream IDs.
        var trimTracks = new List<int>();
        var shareTracks = new List<int>();
        var number = 0;
        foreach (var track in plan.Media.AudioStreams)
        {
            number++;
            if (plan.TrimStreams.Contains(track.Index))
            {
                trimTracks.Add(number);
            }
            if (plan.Share != null && request.Audio.Includes(track.Index))
            {
                shareTracks.Add(number);
            }
        }

        return new ExportPreview(
            plan.Share == null ? SaveMode.Trim : request.Mode,
            range,
            video,
            request.Audio,
            crop,
            request.Trim?.FullPath,
            plan.Share?.File.FullPath,
            trimBytes,
            shareBytes,
            request.Trim?.UsedCreationTime == true || plan.Share?.File.UsedCreationTime == true,
            string.Join(Environment.NewLine, commands),
            warnings.Count == 0 ? null : string.Join(" ", warnings),
            plan.Share == null ? null : new ContainerRules(plan.Share.File.Extension).MixFormat,
            trimTracks.AsReadOnly(),
            shareTracks.AsReadOnly()
        );

        long Include(FileSizeEstimate estimate)
        {
            if (estimate.Warning != null)
            {
                warnings.Add(estimate.Warning);
            }
            return estimate.Bytes;
        }
    }

    private static string Command(FFMpegArgumentProcessor processor)
    {
        var options = GlobalFFOptions.Current;
        var log = options.LogLevel is { } level ? $" -v {level.ToString().ToLowerInvariant()}" : string.Empty;
        // FFMpegCore appends the log level and progress flag only at launch.
        return $"\"{GlobalFFOptions.GetFFMpegBinaryPath(options)}\" {processor.Arguments}{log} -stats";
    }

    public static FileSizeEstimate? EstimateMain(
        TimeSpan duration,
        VideoSettings video,
        AudioSelection audio,
        VideoExtension container,
        IMediaAnalysis media
    )
    {
        var bitrate = (video.Reencode ? video.BitrateKbps * 1000L : null) ?? media.PrimaryVideoStream?.BitRate;
        if (bitrate is not > 0)
        {
            return null;
        }
        var tracks = media.AudioStreams.Where(track => audio.Includes(track.Index));
        ContainerRules? mix = audio.Mode == AudioMode.Mix ? new ContainerRules(container) : null;
        return Estimate(duration, bitrate.Value, tracks, mix);
    }

    private static FileSizeEstimate Estimate(
        TimeSpan duration,
        long videoBitrate,
        IEnumerable<AudioStream> tracks,
        ContainerRules? mix
    )
    {
        string? warning = null;
        var audio = tracks.ToArray();
        var rate = (double)videoBitrate;
        if (audio.Length > 0 && mix?.Container == VideoExtension.WebM)
        {
            warning = $"The mix converts audio to {mix.Value.MixFormat}. The size estimate excludes the mix.";
        }
        else if (audio.Length > 0 && mix is { } rules)
        {
            // FFmpeg's native AAC encoder uses one rate per channel element (aacenc.c).
            var channels = audio[0].Channels;
            if (channels is 1 or 2 && audio.All(track => track.Channels == channels))
            {
                rate += channels == 1 ? 69_000 : 128_000;
            }
            else
            {
                warning = $"The size estimate excludes the {rules.MixFormat} mix for this channel layout.";
            }
        }
        else
        {
            if (audio.Any(track => track.BitRate is not > 0))
            {
                warning = "The size estimate excludes audio tracks with unknown bitrates.";
            }
            rate += audio.Where(track => track.BitRate > 0).Sum(track => (double)track.BitRate.GetValueOrDefault());
        }

        return new FileSizeEstimate((long)Math.Round(rate * duration.TotalSeconds / 8), warning);
    }
}
