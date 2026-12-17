using ClipChopper.Domain;
using Xunit;

namespace ClipChopper.Compression.Tests;

public sealed class VideoSettingsTests
{
    public VideoSettingsTests()
    {
    }

    [Fact]
    public void OffersBothCpuEncodersAndThreeNvencEncoders()
    {
        Assert.Equal(["libx264", "libx265", "h264_nvenc", "hevc_nvenc", "av1_nvenc"], VideoSettings.Encoders);
    }

    [Theory]
    [InlineData("libx264")]
    [InlineData("libx265")]
    public void CpuEncodersOfferNamedPresets(string encoder)
    {
        string[] expected =
        [
            "ultrafast", "superfast", "veryfast", "faster", "fast",
            "medium", "slow", "slower", "veryslow", "placebo",
        ];

        Assert.Equal(expected, VideoSettings.PresetsFor(encoder));
        Assert.Equal("medium", VideoSettings.DefaultPresetFor(encoder));
    }

    [Theory]
    [InlineData("h264_nvenc")]
    [InlineData("hevc_nvenc")]
    [InlineData("av1_nvenc")]
    public void NvencEncodersOfferNumberedPresets(string encoder)
    {
        Assert.Equal(["p1", "p2", "p3", "p4", "p5", "p6", "p7"], VideoSettings.PresetsFor(encoder));
        Assert.Equal("p4", VideoSettings.DefaultPresetFor(encoder));
    }

    [Fact]
    public void RejectsValuesOutsideTheVideoPageChoices()
    {
        Assert.False(new VideoSettings { Height = 721 }.IsValid());
        Assert.False(new VideoSettings { FrameRate = 0 }.IsValid());
        Assert.False(new VideoSettings { BitrateKbps = -1 }.IsValid());
        // A settings file can contain null for a required string.
        Assert.False(new VideoSettings { Encoder = null! }.IsValid());
        Assert.False(new VideoSettings { Preset = null! }.IsValid());
    }

    [Fact]
    public void DoesNotOfferPresetsForMissingOrUnknownEncoders()
    {
        const string unknown = "x264";

        // Exercise both public guards with a missing encoder.
        Assert.Throws<ArgumentNullException>("encoder", () => VideoSettings.PresetsFor(null!));
        Assert.Throws<ArgumentNullException>("encoder", () => VideoSettings.DefaultPresetFor(null!));
        Assert.Throws<ArgumentOutOfRangeException>("encoder", () => VideoSettings.PresetsFor(unknown));
        Assert.Throws<ArgumentOutOfRangeException>("encoder", () => VideoSettings.DefaultPresetFor(unknown));
    }
}
