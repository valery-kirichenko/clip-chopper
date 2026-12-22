using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using ClipChopper.Compression.TargetSize;
using ClipChopper.Compression.Tests.Infrastructure;
using Xunit;

namespace ClipChopper.Compression.Tests.TargetSize;

public sealed class TargetSizeEncoderTests
{
    private static readonly TargetSizeBudget Budget = new(100, 1, 1000);

    [Theory]
    [InlineData(99)]
    [InlineData(100)]
    public async Task StopsAtTheFirstFit(int bytes)
    {
        var file = new TestEncodedFile(bytes);
        var passes = new RecordingPassEncoder(file);
        var encoder = new TargetSizeEncoder<TestEncodedFile>(Budget, passes);

        using (var result = await encoder.EncodeAsync())
        {
            Assert.Equal(new TargetSizePass(1, 1000), Assert.Single(passes.Passes));
            Assert.Same(file, result.File);
            Assert.False(file.IsDisposed);
            Assert.Equal(new TargetSizeResult(100, bytes, 1), result.Size);
            Assert.False(result.Size.ExceedsLimit);
        }
        Assert.True(file.IsDisposed);
    }

    [Theory]
    [InlineData(99, 2)]
    [InlineData(108, 3)]
    public async Task ReturnsTheSecondFileAndReleasesEveryOtherFile(int secondBytes, int count)
    {
        var first = new TestEncodedFile(120);
        var second = new TestEncodedFile(secondBytes);
        var third = new TestEncodedFile(115);
        var passes = new RecordingPassEncoder(first, second, third);
        var encoder = new TargetSizeEncoder<TestEncodedFile>(Budget, passes);

        using var result = await encoder.EncodeAsync();

        Assert.Equal(count, passes.Passes.Count);
        Assert.Equal(new TargetSizePass(2, 833), passes.Passes[1]);
        Assert.Same(second, result.File);
        Assert.False(second.IsDisposed);
        Assert.Equal(new TargetSizeResult(100, secondBytes, 2), result.Size);
        Assert.Equal(secondBytes > 100, result.Size.ExceedsLimit);
        Assert.True(first.IsDisposed);
        if (count == 3)
        {
            Assert.Equal(new TargetSizePass(3, 771), passes.Passes[2]);
            Assert.True(third.IsDisposed);
        }
    }

    [Fact]
    public async Task CancellationDisposesBothCompletedOutputs()
    {
        using var stop = new CancellationTokenSource();
        var first = new TestEncodedFile(120);
        var second = new TestEncodedFile(99);
        var passes = new RecordingPassEncoder(first, second) { CancelOnLastFile = stop };
        var encoder = new TargetSizeEncoder<TestEncodedFile>(Budget, passes);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => encoder.EncodeAsync(stop.Token));

        Assert.True(first.IsDisposed);
        Assert.True(second.IsDisposed);
    }

    [Fact]
    public async Task ReusingTheRetainedOutputCannotReturnADisposedWinner()
    {
        var file = new TestEncodedFile(120);
        var encoder = new TargetSizeEncoder<TestEncodedFile>(Budget, new RecordingPassEncoder(file, file));

        await Assert.ThrowsAsync<InvalidOperationException>(() => encoder.EncodeAsync());

        Assert.True(file.IsDisposed);
    }

    [Fact]
    public async Task FailedRetryDisposesTheEarlierFile()
    {
        var first = new TestEncodedFile(120);
        var encoder = new TargetSizeEncoder<TestEncodedFile>(Budget, new RecordingPassEncoder(first));

        await Assert.ThrowsAsync<IOException>(() => encoder.EncodeAsync());

        Assert.True(first.IsDisposed);
    }

    [Fact]
    public async Task RejectsAnEmptyFileAndReleasesThePreviousCandidate()
    {
        var first = new TestEncodedFile(120);
        var empty = new TestEncodedFile(0);
        var encoder = new TargetSizeEncoder<TestEncodedFile>(Budget, new RecordingPassEncoder(first, empty));

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => encoder.EncodeAsync());

        Assert.True(first.IsDisposed);
        Assert.True(empty.IsDisposed);
    }

    [Fact]
    public async Task NeverRepeatsTheLowestRate()
    {
        var passes = new RecordingPassEncoder(new TestEncodedFile(long.MaxValue), new TestEncodedFile(101));
        var encoder = new TargetSizeEncoder<TestEncodedFile>(Budget, passes);

        using var result = await encoder.EncodeAsync();

        Assert.Equal(new TargetSizePass(2, 1), passes.Passes[1]);
        Assert.Equal(new TargetSizeResult(100, 101, 2), result.Size);
    }

    [Fact]
    public async Task LowersTheRateEvenForOneExtraByteAtTheLargestLimit()
    {
        var budget = new TargetSizeBudget(long.MaxValue - 1, 1, int.MaxValue);
        var passes = new RecordingPassEncoder(new TestEncodedFile(long.MaxValue), new TestEncodedFile(1));
        var encoder = new TargetSizeEncoder<TestEncodedFile>(budget, passes);

        using var result = await encoder.EncodeAsync();

        Assert.Equal(new TargetSizePass(2, int.MaxValue - 1), passes.Passes[1]);
        Assert.Equal(2, result.Size.Attempt);
    }

    [Fact]
    public void RejectsAMissingOrInfeasibleBudget()
    {
        var passes = new RecordingPassEncoder();
        Assert.Throws<ArgumentNullException>(() => new TargetSizeEncoder<TestEncodedFile>(null!, passes));
        Assert.Throws<ArgumentException>(() => new TargetSizeEncoder<TestEncodedFile>(Budget with { VideoKbps = null }, passes));
    }
}
