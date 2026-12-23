using System;
using System.Collections.Generic;
using System.Numerics;
using ClipChopper.Domain.Media;

namespace ClipChopper.Compression.TargetSize;

public sealed record TargetSizeBudget(long LimitBytes, long MinimumBytes, int? VideoKbps)
{
    public const int BytesPerMegabyte = 1_000_000;
    private const int BitsPerKilobit = 1_000;

    public int RequireVideoKbps()
    {
        if (VideoKbps is not > 0 || LimitBytes <= 0)
        {
            var minimum = (decimal)MinimumBytes / BytesPerMegabyte;
            throw new ArgumentException($"Choose a size of at least {minimum:0.######} MB.");
        }
        return VideoKbps.Value;
    }

    /// <summary>
    /// Supply one rate per output track, including a single rate for a mix.
    /// A null video rate means the limit cannot hold the audio and 1 kbit/s of video.
    /// </summary>
    public static TargetSizeBudget Calculate(
        decimal megabytes,
        TimeSpan duration,
        VideoExtension container,
        IReadOnlyList<long?> outputAudioBitsPerSecond
    )
    {
        ArgumentNullException.ThrowIfNull(outputAudioBitsPerSecond);
        ArgumentOutOfRangeException.ThrowIfLessThan(megabytes, 1m / BytesPerMegabyte);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(megabytes, (decimal)long.MaxValue / BytesPerMegabyte);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(duration, TimeSpan.Zero);

        var audioRate = BigInteger.Zero;
        foreach (var rate in outputAudioBitsPerSecond)
        {
            if (rate is not > 0)
            {
                throw new ArgumentException("Choose a known bitrate for each audio track.", nameof(outputAudioBitsPerSecond));
            }
            audioRate += rate.Value;
        }

        // Reserve an initial margin for the container and encoder. Actual file sizes can vary.
        var marginPercent = container == VideoExtension.Mkv || container == VideoExtension.WebM ? 3 : 2;
        var payloadPerByte = 8L * (100 - marginPercent) * TimeSpan.TicksPerSecond;
        var scaledDuration = (BigInteger)duration.Ticks * 100;
        var minimum = ((audioRate + BitsPerKilobit) * scaledDuration + payloadPerByte - 1) / payloadPerByte;
        if (minimum > long.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(outputAudioBitsPerSecond), "The audio exceeds the file size range.");
        }

        var limit = (long)(megabytes * BytesPerMegabyte);
        if (limit < minimum)
        {
            return new TargetSizeBudget(limit, (long)minimum, null);
        }

        var totalRate = (BigInteger)limit * payloadPerByte / scaledDuration;
        var videoKbps = (totalRate - audioRate) / BitsPerKilobit;
        if (videoKbps > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(megabytes), "Choose a smaller size for this duration.");
        }
        return new TargetSizeBudget(limit, (long)minimum, (int)videoKbps);
    }
}
