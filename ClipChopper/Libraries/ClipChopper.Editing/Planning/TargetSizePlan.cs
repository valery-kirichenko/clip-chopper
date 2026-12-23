using System;
using System.Linq;
using ClipChopper.Compression.TargetSize;
using ClipChopper.Domain.Media;
using ClipChopper.Domain.Selection;
using FFMpegCore;

namespace ClipChopper.Editing.Planning;

internal sealed class TargetSizePlan
{
    private const int MixBitsPerSecond = 128_000;
    private readonly bool _mix;

    public TargetSizePlan(
        decimal megabytes,
        TimeSpan duration,
        VideoExtension container,
        AudioSelection audio,
        IMediaAnalysis media
    )
    {
        var tracks = media.AudioStreams.Where(track => audio.Includes(track.Index)).ToArray();
        _mix = audio.Mode == AudioMode.Mix && tracks.Length > 0;
        long?[] rates = _mix ? [MixBitsPerSecond] : tracks.Select(track => track.BitRate).ToArray();
        if (rates.Any(rate => rate is not > 0))
        {
            throw new ArgumentException("An audio bitrate is unknown. Mix the tracks or exclude the affected track.");
        }
        Budget = TargetSizeBudget.Calculate(megabytes, duration, container, rates);
        var kbps = Budget.RequireVideoKbps();
        var bitsPerSecond = kbps * 1000m + rates.Sum(rate => (decimal)rate.GetValueOrDefault());
        var bytes = bitsPerSecond * duration.Ticks / (8 * TimeSpan.TicksPerSecond);
        Estimate = new FileSizeEstimate((long)decimal.Round(bytes), null);
    }

    public TargetSizeBudget Budget { get; }
    public FileSizeEstimate Estimate { get; }

    public string AudioOptions(string options) => _mix ? $"{options} -b:a {MixBitsPerSecond}" : options;
}
