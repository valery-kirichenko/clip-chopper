using Xunit;

namespace ClipChopper.Compression.Tests;

public sealed class TargetSizeAttemptsTests
{
    private static readonly TargetSizeBudget Budget = new(100, 1, 1000);

    public TargetSizeAttemptsTests()
    {
    }

    [Theory]
    [InlineData(99)]
    [InlineData(100)]
    public void StopsWhenTheFirstFileFits(long bytes)
    {
        var attempts = new TargetSizeAttempts(Budget);

        Assert.True(attempts.Record(bytes));

        Assert.Null(attempts.NextVideoKbps);
        Assert.Equal(new TargetSizeResult(Budget.LimitBytes, bytes, 1), attempts.Best);
        Assert.NotNull(attempts.Best);
        Assert.False(attempts.Best.ExceedsLimit);
    }

    [Fact]
    public void StopsWhenTheSecondFileFits()
    {
        var attempts = new TargetSizeAttempts(Budget);
        const long second = 99;

        Assert.True(attempts.Record(120));
        Assert.Equal(833, attempts.NextVideoKbps);
        Assert.True(attempts.Record(second));

        Assert.Null(attempts.NextVideoKbps);
        Assert.Equal(new TargetSizeResult(Budget.LimitBytes, second, 2), attempts.Best);
        Assert.NotNull(attempts.Best);
        Assert.False(attempts.Best.ExceedsLimit);
    }

    [Fact]
    public void KeepsTheSmallestFileWhenTheLastAttemptGrows()
    {
        var attempts = new TargetSizeAttempts(Budget);
        const long second = 108;

        Assert.True(attempts.Record(120));
        Assert.True(attempts.Record(second));
        Assert.Equal(771, attempts.NextVideoKbps);
        Assert.False(attempts.Record(115));

        Assert.Equal(new TargetSizeResult(Budget.LimitBytes, second, 2), attempts.Best);
        Assert.NotNull(attempts.Best);
        Assert.True(attempts.Best.ExceedsLimit);
        Assert.Null(attempts.NextVideoKbps);
        Assert.Throws<InvalidOperationException>(() => attempts.Record(90));
    }

    [Fact]
    public void NeverRepeatsTheLowestRateOrAcceptsAnEmptyFile()
    {
        var attempts = new TargetSizeAttempts(Budget);

        Assert.Throws<ArgumentOutOfRangeException>(() => attempts.Record(0));
        Assert.Equal(0, attempts.Completed);
        Assert.True(attempts.Record(long.MaxValue));
        Assert.Equal(1, attempts.NextVideoKbps);
        Assert.True(attempts.Record(101));

        Assert.Null(attempts.NextVideoKbps);
        Assert.NotNull(attempts.Best);
        Assert.True(attempts.Best.ExceedsLimit);
    }

    [Fact]
    public void LowersTheRateEvenForOneExtraByteAtTheLargestLimit()
    {
        var attempts = new TargetSizeAttempts(new TargetSizeBudget(long.MaxValue - 1, 1, int.MaxValue));

        attempts.Record(long.MaxValue);

        Assert.Equal(int.MaxValue - 1, attempts.NextVideoKbps);
    }

    [Fact]
    public void RejectsAMissingOrInfeasibleBudget()
    {
        Assert.Throws<ArgumentNullException>(() => new TargetSizeAttempts(null!));
        Assert.Throws<ArgumentException>(() => new TargetSizeAttempts(Budget with { VideoKbps = null }));
    }
}
