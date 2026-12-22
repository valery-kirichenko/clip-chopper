using System.Diagnostics;
using ClipChopper.Configuration;
using ClipChopper.Domain;
using ClipChopper.Editing.Encoding;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests.Export;

public sealed class EncoderCheckTests
{
    public EncoderCheckTests()
    {
    }

    [HardwareFact]
    [Trait("Hardware", "NVENC")]
    public async Task StartupReportsOnlyOfferedEncodersThatCanEncodeAFrame()
    {
        RunSafety.ThrowIfStopped();
        using var check = new EncoderCheck(TestPaths.FFmpegDirectory, VideoSettings.Encoders);
        var available = await RunSafety.WaitForEncodersAsync(check);

        var working = VideoSettings.Encoders.Where(encoder => ClipProbe.TryEncodeFrame(encoder, out _)).ToArray();
        Assert.Equal(working.Order(), available.Order());
    }

    [Fact]
    public async Task ExcludesAListedEncoderThatRejectsTheFrame()
    {
        // DV requires a standard frame size. The software H.264 encoder accepts the same input.
        const string incompatible = "dvvideo";
        const string compatible = "libx264";
        var list = new ProcessStartInfo(TestClipFixture.FFmpegPath, "-hide_banner -encoders");
        var result = MediaTool.Run(list, "list encoders", UiTiming.Timeout);
        Assert.Equal(0, result.ExitCode);
        Assert.Contains($" {incompatible} ", result.Output);

        using var check = new EncoderCheck(TestPaths.FFmpegDirectory, [incompatible, compatible]);
        Assert.Equal(compatible, Assert.Single(await RunSafety.WaitForEncodersAsync(check)));
    }

    [Fact]
    public void DisposalWaitsForTheOutstandingCheck()
    {
        var check = new EncoderCheck(TestPaths.FFmpegDirectory, VideoSettings.SoftwareEncoders);
        check.Dispose();
        Assert.True(check.Current.IsCompletedSuccessfully);
        Assert.Null(check.Failure);
    }

    [Fact]
    public async Task RefreshTracksInstallationUntilDisposal()
    {
        using var folder = new FFmpegTestFolder();
        const string encoder = "libx264";
        var check = new EncoderCheck(folder.Bin, [encoder]);
        using (check)
        {
            Assert.Empty(await check.Current);
            folder.Install();
            check.Refresh();
            Assert.Equal(encoder, Assert.Single(await check.Current));
        }

        File.Delete(Path.Combine(folder.Bin, AppConstants.FFmpegExecutable));
        check.Refresh();
        Assert.Equal(encoder, Assert.Single(await check.Current));
    }
}
