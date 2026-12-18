using ClipChopper.Configuration;
using ClipChopper.Editing;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests;

public sealed class EncoderProbeTests
{
    public EncoderProbeTests()
    {
    }

    [Fact]
    public async Task SoftwareTestsNeedNoExecutableCodeAndRefreshChecksTheFileAgain()
    {
        using var folder = new TestSettingsFolder();
        var executable = Path.Combine(folder.Path, AppConstants.FFmpegExecutable);
        File.WriteAllBytes(executable, []);
        using var check = EncoderCheck.ForSoftwareTests(folder.Path);
        Assert.Equal(["libx264", "libx265"], (await check.Current).Order());

        File.Delete(executable);
        check.Refresh();
        Assert.Empty(await check.Current);
        Assert.Null(check.Failure);
    }

    [Fact]
    public async Task RefreshChecksOnlyListedEncodersAndDropsStaleResults()
    {
        var calls = new List<string>();
        var listing = " V..... libx264\n V..... hevc_nvenc\n A..... libx265";
        using var check = new EncoderCheck("unused", Probe);
        Assert.Equal(["libx264"], await check.Current);
        Assert.Collection(
            calls,
            command => Assert.Equal("-encoders", command),
            command => Assert.Contains("-c:v libx264", command),
            command => Assert.Contains("-c:v hevc_nvenc", command)
        );

        listing = " V..... libx265";
        check.Refresh();
        Assert.Equal(["libx265"], await check.Current);

        Task<string?> Probe(string executable, string arguments, CancellationToken token)
        {
            calls.Add(arguments);
            return Task.FromResult(arguments == "-encoders" ? listing : arguments.Contains("nvenc") ? null : "");
        }
    }

    [Fact]
    public async Task UnconfirmedExitStopsLaterProbesAndRefresh()
    {
        var calls = new List<string>();
        using var check = new EncoderCheck("unused", Probe);
        var first = check.Current;
        Assert.Empty(await first);
        Assert.Equal("FFmpeg did not exit.", check.Failure);
        check.Refresh();
        Assert.Same(first, check.Current);
        Assert.Collection(
            calls,
            listing => Assert.Equal("-encoders", listing),
            frame => Assert.Contains("libx264", frame)
        );

        Task<string?> Probe(string executable, string arguments, CancellationToken token)
        {
            calls.Add(arguments);
            return arguments == "-encoders"
                ? Task.FromResult<string?>(" V..... libx264\n V..... hevc_nvenc")
                : throw new TimeoutException("FFmpeg did not exit.");
        }
    }

    [Fact]
    public async Task DisposeWaitsForTheActiveProbeAndCancelsTheRest()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        var check = new EncoderCheck("unused", Probe);
        using (check)
        {
            await started.Task.WaitAsync(UiTiming.Timeout);
        }

        Assert.True(check.Current.IsCompletedSuccessfully);
        Assert.Empty(await check.Current);
        Assert.Equal(1, calls);
        Assert.Null(check.Failure);

        async Task<string?> Probe(string executable, string arguments, CancellationToken token)
        {
            calls++;
            started.TrySetResult();
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                return " V..... libx264";
            }

            return null;
        }
    }
}
