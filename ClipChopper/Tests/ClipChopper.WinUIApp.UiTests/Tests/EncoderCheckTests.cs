using ClipChopper.Configuration;
using ClipChopper.WinUIApp.UiTests.Driver;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests;

public sealed class EncoderCheckTests
{
    public EncoderCheckTests()
    {
    }

    [Fact]
    public async Task FailedFrameExcludesOnlyThatEncoderFromTheRealFFmpegList()
    {
        const string rejected = "libx264";
        const string working = "libx265";
        var tool = Path.Combine(TestPaths.FFmpegDirectory, AppConstants.FFmpegExecutable);
        var available = await EncoderCheck.CheckAsync(arguments =>
        {
            var command = arguments.Replace(rejected, "missing_encoder", StringComparison.Ordinal);
            return EncoderCheck.RunAsync(tool, command, CancellationToken.None);
        });

        Assert.DoesNotContain(rejected, available);
        Assert.Contains(working, available);
    }

    [Fact]
    public async Task OnlyAnExactVideoEntryWithASuccessfulEncodeIsAvailable()
    {
        const string listing = """
             V....D libx264rgb       RGB video
             V....D hevc_nvenc       NVIDIA HEVC
             V....D libx265          HEVC
             A..... h264_nvenc       Wrong stream type
            """;

        var available = await EncoderCheck.CheckAsync(arguments =>
        {
            string? output = arguments switch
            {
                "-encoders" => listing,
                _ when arguments.Contains("-c:v hevc_nvenc ") => null,
                _ => string.Empty,
            };
            return Task.FromResult(output);
        });

        Assert.Equal("libx265", Assert.Single(available));
    }
}
