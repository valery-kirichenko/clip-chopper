using ClipChopper.Domain;
using Xunit;

namespace ClipChopper.Compression.Tests;

public sealed class VideoArgumentsTests
{
    public VideoArgumentsTests()
    {
    }

    [Fact]
    public void TagsOnlyHevcForMp4Playback()
    {
        var profile = Profile();
        Assert.Contains("-tag:v hvc1", VideoArguments.Build(profile with { Encoder = "libx265" }, sourceBitrate: null, crop: null));
        Assert.Contains("-tag:v hvc1", VideoArguments.Build(profile with { Encoder = "hevc_nvenc", Preset = "p5" }, sourceBitrate: null, crop: null));
        Assert.DoesNotContain("-tag:v", VideoArguments.Build(profile, sourceBitrate: null, crop: null));
        Assert.DoesNotContain("-tag:v", VideoArguments.Build(profile with { Encoder = "av1_nvenc", Preset = "p5" }, sourceBitrate: null, crop: null));
    }

    [Fact]
    public void KeepAsIsIgnoresEncodingChoicesAndNeedsNoSourceBitrate()
    {
        var settings = Profile() with { Reencode = false, Height = 720, FrameRate = 30, BitrateKbps = null };

        Assert.Equal("-c:v copy", VideoArguments.Build(settings, sourceBitrate: null, crop: null));
    }

    [Theory]
    [InlineData("libx264", "slow")]
    [InlineData("libx265", "veryfast")]
    [InlineData("h264_nvenc", "p1")]
    [InlineData("hevc_nvenc", "p7")]
    [InlineData("av1_nvenc", "p3")]
    public void UsesTheSelectedEncoderAndPresetWithoutResamplingTheSource(string encoder, string preset)
    {
        var settings = Profile() with { Encoder = encoder, Preset = preset };

        var arguments = VideoArguments.Build(settings, sourceBitrate: 8_000_000, crop: null);

        Assert.Contains($"-c:v {encoder}", arguments);
        Assert.Contains($"-preset {preset}", arguments);
        Assert.Contains("-b:v 2500k", arguments);
        Assert.DoesNotContain("-vf", arguments);
        Assert.DoesNotContain("-r ", arguments);
    }

    [Fact]
    public void ConvertsFrameRateBeforeScalingToAnEvenWidth()
    {
        var settings = Profile() with { Height = 720, FrameRate = 30 };

        var arguments = VideoArguments.Build(settings, sourceBitrate: null, crop: null);

        Assert.Contains("-vf fps=30,scale=-2:720", arguments);
        Assert.DoesNotContain("-r ", arguments);
    }

    [Fact]
    public void SourceBitratePreservesBitsPerSecondWithoutRounding()
    {
        var settings = Profile() with { BitrateKbps = null, FrameRate = 60 };

        var arguments = VideoArguments.Build(settings, sourceBitrate: 4_321_678, crop: null);

        Assert.Matches(@"-b:v 4321678(\s|$)", arguments);
        Assert.Contains("-vf fps=60", arguments);
        Assert.DoesNotContain("scale=", arguments);
    }

    [Fact]
    public void ResizingAloneKeepsTheSourceFrameRate()
    {
        var arguments = VideoArguments.Build(Profile() with { Height = 1080 }, sourceBitrate: null, crop: null);

        Assert.Contains("-vf scale=-2:1080", arguments);
        Assert.DoesNotContain("fps=", arguments);
        Assert.DoesNotContain("-r ", arguments);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0L)]
    [InlineData(-1L)]
    public void SourceBitrateNeedsAPositiveMeasurement(long? bitrate)
    {
        var settings = Profile() with { BitrateKbps = null };

        Assert.Throws<ArgumentOutOfRangeException>(() => VideoArguments.Build(settings, bitrate, crop: null));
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
    [InlineData("libx265", null)]
    public void RejectsUnknownEncodersAndIncompatiblePresets(string encoder, string? preset)
    {
        var settings = Profile() with { Encoder = encoder, Preset = preset };

        Assert.Throws<ArgumentException>(() => VideoArguments.Build(settings, sourceBitrate: null, crop: null));
    }

    [Fact]
    public void RejectsUnsupportedOutputValues()
    {
        var settings = Profile();

        Assert.Throws<ArgumentException>(() => VideoArguments.Build(settings with { Height = 721 }, sourceBitrate: null, crop: null));
        Assert.Throws<ArgumentException>(() => VideoArguments.Build(settings with { FrameRate = 0 }, sourceBitrate: null, crop: null));
        Assert.Throws<ArgumentException>(() => VideoArguments.Build(settings with { BitrateKbps = -1 }, sourceBitrate: null, crop: null));
    }

    [Fact]
    public void RejectsMissingSettings()
    {
        // Supply a null reference to test the public guard.
        Assert.Throws<ArgumentNullException>(() => VideoArguments.Build(null!, sourceBitrate: null, crop: null));
    }

    private static VideoSettings Profile() => new(Reencode: true, Encoder: "libx264")
    {
        Preset = "fast",
        BitrateKbps = 2_500,
    };
}
