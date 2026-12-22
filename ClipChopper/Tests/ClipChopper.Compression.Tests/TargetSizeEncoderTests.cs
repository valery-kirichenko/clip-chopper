using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace ClipChopper.Compression.Tests;

public sealed class TargetSizeEncoderTests
{
    private static readonly TargetSizeBudget Budget = new(100, 1, 1000);
    private readonly TargetSizeEncoder _encoder = new(Budget);

    public TargetSizeEncoderTests()
    {
    }

    [Theory]
    [InlineData(99)]
    [InlineData(100)]
    public async Task StopsAtTheFirstFit(int bytes)
    {
        var (output, size) = await _encoder.EncodeAsync((pass, _) =>
        {
            Assert.Equal(new TargetSizePass(1, 1000), pass);
            return Task.FromResult((new MemoryStream(new byte[bytes]), (long)bytes));
        });

        using var winner = output;
        Assert.Equal(new TargetSizeResult(100, winner.Length, 1), size);
        Assert.False(size.ExceedsLimit);
    }

    [Theory]
    [InlineData(99, 2)]
    [InlineData(108, 3)]
    public async Task ReturnsTheSecondFileAndReleasesEveryOtherFile(int secondBytes, int count)
    {
        int[] lengths = [120, secondBytes, 115];
        int[] rates = [1000, 833, 771];
        var files = new List<MemoryStream>();
        var (output, size) = await _encoder.EncodeAsync((pass, _) =>
        {
            Assert.Equal(files.Count + 1, pass.Number);
            Assert.Equal(rates[files.Count], pass.VideoKbps);
            var file = new MemoryStream(new byte[lengths[files.Count]]);
            files.Add(file);
            return Task.FromResult((file, file.Length));
        });

        using var winner = output;
        Assert.Equal(count, files.Count);
        Assert.Same(files[1], winner);
        Assert.Equal(secondBytes, winner.Length);
        Assert.Equal(new TargetSizeResult(100, secondBytes, 2), size);
        Assert.Equal(secondBytes > 100, size.ExceedsLimit);
        Assert.False(files[0].CanRead);
        if (count == 3)
        {
            Assert.False(files[2].CanRead);
        }
    }

    [Fact]
    public async Task CancellationDisposesBothCompletedOutputs()
    {
        using var stop = new CancellationTokenSource();
        using var first = new MemoryStream();
        using var second = new MemoryStream();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _encoder.EncodeAsync((pass, token) =>
        {
            Assert.Equal(stop.Token, token);
            if (pass.Number == 1)
            {
                return Task.FromResult((first, 120L));
            }
            stop.Cancel();
            return Task.FromResult((second, 99L));
        }, stop.Token));

        Assert.False(first.CanRead);
        Assert.False(second.CanRead);
    }

    [Fact]
    public async Task ReusingTheRetainedOutputCannotReturnADisposedWinner()
    {
        using var file = new MemoryStream();
        await Assert.ThrowsAsync<InvalidOperationException>(() => _encoder.EncodeAsync((pass, _) =>
            Task.FromResult((file, pass.Number == 1 ? 120L : 95L))));
        Assert.False(file.CanRead);
    }

    [Fact]
    public async Task FailedRetryDisposesTheEarlierFile()
    {
        using var first = new MemoryStream();
        await Assert.ThrowsAsync<IOException>(() => _encoder.EncodeAsync((pass, _) =>
            pass.Number == 1 ? Task.FromResult((first, 120L)) : throw new IOException()));
        Assert.False(first.CanRead);
    }

    [Fact]
    public async Task NeverRepeatsTheLowestRateOrAcceptsAnEmptyFile()
    {
        using var empty = new MemoryStream();
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            _encoder.EncodeAsync((_, _) => Task.FromResult((empty, 0L))));
        Assert.False(empty.CanRead);

        var (output, size) = await _encoder.EncodeAsync((pass, _) =>
        {
            Assert.Equal(pass.Number == 1 ? 1000 : 1, pass.VideoKbps);
            return Task.FromResult((new MemoryStream(), pass.Number == 1 ? long.MaxValue : 101L));
        });
        using var winner = output;
        Assert.Equal(new TargetSizeResult(100, 101, 2), size);
    }

    [Fact]
    public async Task LowersTheRateEvenForOneExtraByteAtTheLargestLimit()
    {
        var encoder = new TargetSizeEncoder(new TargetSizeBudget(long.MaxValue - 1, 1, int.MaxValue));
        var (output, size) = await encoder.EncodeAsync((pass, _) =>
        {
            Assert.Equal(pass.Number == 1 ? int.MaxValue : int.MaxValue - 1, pass.VideoKbps);
            return Task.FromResult((new MemoryStream(), pass.Number == 1 ? long.MaxValue : 1L));
        });
        using var winner = output;
        Assert.Equal(2, size.Attempt);
    }

    [Fact]
    public void RejectsAMissingOrInfeasibleBudget()
    {
        Assert.Throws<ArgumentNullException>(() => new TargetSizeEncoder(null!));
        Assert.Throws<ArgumentException>(() => new TargetSizeEncoder(Budget with { VideoKbps = null }));
    }
}
