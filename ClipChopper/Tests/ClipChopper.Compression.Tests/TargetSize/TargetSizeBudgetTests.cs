using ClipChopper.Compression.TargetSize;
using ClipChopper.Domain.Media;
using Xunit;

namespace ClipChopper.Compression.Tests.TargetSize;

public sealed class TargetSizeBudgetTests
{
    public TargetSizeBudgetTests()
    {
    }

    [Fact]
    public void ReservesOnlyTheTracksInTheOutput()
    {
        var duration = TimeSpan.FromSeconds(150);
        var silent = TargetSizeBudget.Calculate(20, duration, VideoExtension.Mp4, []);
        var mix = TargetSizeBudget.Calculate(20, duration, VideoExtension.Mp4, [128_000]);
        var separate = TargetSizeBudget.Calculate(20, duration, VideoExtension.Mp4, [128_000, 96_500]);

        Assert.Equal(20_000_000, silent.LimitBytes);
        Assert.Equal(1045, silent.VideoKbps);
        Assert.Equal(917, mix.VideoKbps);
        Assert.Equal(820, separate.VideoKbps);
    }

    [Fact]
    public void ReservesSpaceForEachContainer()
    {
        var duration = TimeSpan.FromSeconds(8);

        Assert.Equal(980, TargetSizeBudget.Calculate(1, duration, VideoExtension.Mp4, []).VideoKbps);
        Assert.Equal(980, TargetSizeBudget.Calculate(1, duration, VideoExtension.Mov, []).VideoKbps);
        Assert.Equal(970, TargetSizeBudget.Calculate(1, duration, VideoExtension.Mkv, []).VideoKbps);
        Assert.Equal(970, TargetSizeBudget.Calculate(1, duration, VideoExtension.WebM, []).VideoKbps);
    }

    [Fact]
    public void RoundsTheLimitDownAndTheMinimumUpToWholeBytes()
    {
        var duration = TimeSpan.FromSeconds(1);
        long?[] audio = [195_000];
        var shortByOne = TargetSizeBudget.Calculate(0.0249999m, duration, VideoExtension.Mov, audio);
        var exact = TargetSizeBudget.Calculate(0.025m, duration, VideoExtension.Mov, audio);
        var longer = TargetSizeBudget.Calculate(0.025m, duration.Add(TimeSpan.FromTicks(1)), VideoExtension.Mov, audio);

        Assert.Equal(24_999, shortByOne.LimitBytes);
        Assert.Equal(25_000, shortByOne.MinimumBytes);
        Assert.Null(shortByOne.VideoKbps);
        Assert.Equal(1, exact.VideoKbps);
        Assert.Equal(25_001, longer.MinimumBytes);
        Assert.Null(longer.VideoKbps);
    }

    [Fact]
    public void RequiresEveryOutputRateEvenWhenOneTrackFits()
    {
        var duration = TimeSpan.FromSeconds(60);
        Assert.Throws<ArgumentException>(() => TargetSizeBudget.Calculate(5, duration, VideoExtension.Mkv, [96_000, null]));
        Assert.Throws<ArgumentException>(() => TargetSizeBudget.Calculate(5, duration, VideoExtension.Mkv, [0]));
        Assert.Throws<ArgumentException>(() => TargetSizeBudget.Calculate(5, duration, VideoExtension.Mkv, [-1]));
    }

    [Fact]
    public void RejectsInvalidLimitsAndDurations()
    {
        var duration = TimeSpan.FromSeconds(1);
        Assert.Throws<ArgumentOutOfRangeException>(() => TargetSizeBudget.Calculate(0, duration, VideoExtension.Mp4, []));
        Assert.Throws<ArgumentOutOfRangeException>(() => TargetSizeBudget.Calculate(-1, duration, VideoExtension.Mp4, []));
        Assert.Throws<ArgumentOutOfRangeException>(() => TargetSizeBudget.Calculate(1, TimeSpan.Zero, VideoExtension.Mp4, []));
        Assert.Throws<ArgumentOutOfRangeException>(() => TargetSizeBudget.Calculate(1, -duration, VideoExtension.Mp4, []));
    }

    [Fact]
    public void ChecksTheFileAndEncoderRangesBeforeConversion()
    {
        var duration = TimeSpan.MaxValue;
        var longClip = TargetSizeBudget.Calculate(1_000_000_000m, duration, VideoExtension.WebM, []);
        Assert.Equal(8, longClip.VideoKbps);
        Assert.Throws<ArgumentOutOfRangeException>(() => TargetSizeBudget.Calculate(decimal.MaxValue, duration, VideoExtension.Mkv, []));
        Assert.Throws<ArgumentOutOfRangeException>(() => TargetSizeBudget.Calculate(1, TimeSpan.FromTicks(1), VideoExtension.Mkv, []));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            TargetSizeBudget.Calculate(1, duration, VideoExtension.Mkv, [long.MaxValue, long.MaxValue]));
    }
}
