using ClipChopper.Domain;
using Xunit;

namespace ClipChopper.Compression.Tests;

public sealed class VideoArgumentsTests
{
    public VideoArgumentsTests()
    {
    }

    [Fact]
    public void NewProfileKeepsSourceDimensionsAndFrameRate()
    {
        var arguments = VideoArguments.Build(new VideoSettings());

        Assert.Equal("-c:v hevc_nvenc -preset p4 -b:v 5000k", arguments);
    }

    [Fact]
    public void KeepAsIsIgnoresEncodingChoicesAndNeedsNoSourceBitrate()
    {
        var settings = new VideoSettings
        {
            Reencode = false,
            Height = 720,
            FrameRate = 30,
            BitrateKbps = null,
        };

        Assert.Equal("-c:v copy", VideoArguments.Build(settings));
    }

    [Theory]
    [InlineData("libx264", "slow")]
    [InlineData("libx265", "veryfast")]
    [InlineData("h264_nvenc", "p1")]
    [InlineData("hevc_nvenc", "p7")]
    [InlineData("av1_nvenc", "p3")]
    public void ScalesToAnEvenWidthAndUsesTheSelectedFrameRateAndBitrate(string encoder, string preset)
    {
        var settings = new VideoSettings
        {
            Encoder = encoder,
            Preset = preset,
            Height = 720,
            FrameRate = 30,
            BitrateKbps = 2_500,
        };

        var arguments = VideoArguments.Build(settings, sourceBitrate: 8_000_000);

        Assert.Equal($"-c:v {encoder} -preset {preset} -vf fps=30,scale=-2:720 -b:v 2500k", arguments);
    }

    [Fact]
    public void SourceBitratePreservesBitsPerSecondWithoutRounding()
    {
        var settings = new VideoSettings { BitrateKbps = null, FrameRate = 60 };

        var arguments = VideoArguments.Build(settings, sourceBitrate: 4_321_678);

        Assert.Equal("-c:v hevc_nvenc -preset p4 -vf fps=60 -b:v 4321678", arguments);
    }

    [Fact]
    public void ResizingAloneKeepsTheSourceFrameRate()
    {
        var settings = new VideoSettings { Height = 1080 };

        Assert.Equal("-c:v hevc_nvenc -preset p4 -vf scale=-2:1080 -b:v 5000k", VideoArguments.Build(settings));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0L)]
    [InlineData(-1L)]
    public void SourceBitrateNeedsAPositiveMeasurement(long? bitrate)
    {
        var settings = new VideoSettings { BitrateKbps = null };

        Assert.Throws<ArgumentOutOfRangeException>("sourceBitrate", () => VideoArguments.Build(settings, bitrate));
    }

    [Theory]
    [InlineData("libx264", "p1")]
    [InlineData("libx265", "p7")]
    [InlineData("h264_nvenc", "medium")]
    [InlineData("hevc_nvenc", "p8")]
    [InlineData("av1_nvenc", "slow")]
    [InlineData("other_nvenc", "p4")]
    [InlineData("libx264 -an", "fast")]
    [InlineData("libx265", "fast -an")]
    public void RejectsUnknownEncodersAndIncompatiblePresets(string encoder, string preset)
    {
        var settings = new VideoSettings { Encoder = encoder, Preset = preset };

        Assert.Throws<ArgumentException>("settings", () => VideoArguments.Build(settings));
    }

    [Fact]
    public void RejectsMissingSettings()
    {
        // Supply a null reference to test the public guard.
        Assert.Throws<ArgumentNullException>("settings", () => VideoArguments.Build(null!));
    }
}
