using ClipChopper.Domain;
using ClipChopper.Editing;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests;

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
    public async Task RefreshFindsOnlyTheRequestedEncoderAfterInstallation()
    {
        using var folder = new FFmpegTestFolder();
        const string encoder = "libx264";
        using var check = new EncoderCheck(folder.Bin, [encoder]);
        Assert.Empty(await check.Current);

        folder.Install();
        check.Refresh();

        Assert.Equal(encoder, Assert.Single(await check.Current));
    }
}
