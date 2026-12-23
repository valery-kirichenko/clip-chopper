using ClipChopper.Compression.Arguments;
using ClipChopper.Domain;
using ClipChopper.Domain.Media;
using ClipChopper.Domain.Selection;
using Xunit;

namespace ClipChopper.Compression.Tests.Arguments;

public sealed class VideoArgumentsTests
{
    public VideoArgumentsTests()
    {
    }

    [Fact]
    public void RejectsACropWithoutACompletePixelBlock()
    {
        var crop = new CropRegion(1, 1, 0, 0, false);
        Assert.Throws<InvalidOperationException>(() => VideoArguments.Build(Profile(), 1_000_000, crop, VideoExtension.Mp4));
    }

    [Fact]
    public void TagsOnlyHevcForMp4Playback()
    {
        var profile = Profile();
        var presets = new VideoPresets("fast", "p5");
        Assert.Contains("-tag:v hvc1", VideoArguments.Build(profile.WithEncoder(VideoEncoder.X265, presets)));
        Assert.Contains("-tag:v hvc1", VideoArguments.Build(profile.WithEncoder(VideoEncoder.HevcNvenc, presets)));
        Assert.DoesNotContain("-tag:v", VideoArguments.Build(profile));
        Assert.DoesNotContain("-tag:v", VideoArguments.Build(profile.WithEncoder(VideoEncoder.Av1Nvenc, presets)));
    }

    [Fact]
    public void KeepAsIsIgnoresEncodingChoicesAndNeedsNoSourceBitrate()
    {
        var settings = Profile() with { Reencode = false, Height = 720, FrameRate = 30, BitrateKbps = null };

        Assert.Equal("-c:v copy", VideoArguments.Build(settings));
    }

    [Theory]
    [InlineData("libx264", "slow")]
    [InlineData("libx265", "veryfast")]
    [InlineData("h264_nvenc", "p1")]
    [InlineData("hevc_nvenc", "p7")]
    [InlineData("av1_nvenc", "p3")]
    public void UsesTheSelectedEncoderAndPresetWithoutResamplingTheSource(string encoder, string preset)
    {
        var selected = VideoEncoder.FromName(encoder);
        Assert.NotNull(selected);
        var settings = new VideoSettings(true, selected) { Preset = preset, BitrateKbps = 2500 };

        var arguments = VideoArguments.Build(settings, sourceBitrate: 8_000_000);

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

        var arguments = VideoArguments.Build(settings);

        Assert.Contains("-vf fps=30,scale=-2:720", arguments);
        Assert.DoesNotContain("-r ", arguments);
    }

    [Fact]
    public void KeepsCustomValuesInTheEncodingCommand()
    {
        var settings = Profile() with { Height = 900, FrameRate = 48, BitrateKbps = 6500 };

        var arguments = VideoArguments.Build(settings);

        Assert.Contains($"-vf fps={settings.FrameRate},scale=-2:{settings.Height} -b:v {settings.BitrateKbps}k", arguments);
    }

    [Fact]
    public void TypedValuesKeepTheCalculatedRateAndAllowAnExplicitSource()
    {
        const string bitrate = "1045";
        var settings = Profile().WithValues("Source", "Source", bitrate);
        var arguments = VideoArguments.Build(settings);

        Assert.DoesNotContain("-vf", arguments);
        Assert.EndsWith($"-b:v {bitrate}k", arguments);
        var source = settings.WithValues("Source", "Source", "Source");
        Assert.Throws<ArgumentOutOfRangeException>(() => VideoArguments.Build(source));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("0")]
    [InlineData("01")]
    [InlineData("-2")]
    [InlineData("1.5")]
    [InlineData("2147483648")]
    [InlineData("48 fps")]
    public void RejectsInvalidTextEvenWhenTheSourceBitrateIsKnown(string text)
    {
        var settings = Profile();

        Assert.Throws<ArgumentException>(() => VideoArguments.Build(settings.WithValues(text, "48", "1045")));
        Assert.Throws<ArgumentException>(() => VideoArguments.Build(settings.WithValues("900", text, "1045")));
        Assert.Throws<ArgumentException>(() => VideoArguments.Build(settings.WithValues("900", "48", text), 8000000));
    }

    [Fact]
    public void SourceBitratePreservesBitsPerSecondWithoutRounding()
    {
        var settings = Profile() with { BitrateKbps = null, FrameRate = 60 };

        var arguments = VideoArguments.Build(settings, sourceBitrate: 4_321_678);

        Assert.Matches(@"-b:v 4321678(\s|$)", arguments);
        Assert.Contains("-vf fps=60", arguments);
        Assert.DoesNotContain("scale=", arguments);
    }

    [Fact]
    public void ResizingAloneKeepsTheSourceFrameRate()
    {
        var arguments = VideoArguments.Build(Profile() with { Height = 1080 });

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

        Assert.Throws<ArgumentOutOfRangeException>(() => VideoArguments.Build(settings, bitrate));
    }

    [Theory]
    [InlineData("libx264", "p1")]
    [InlineData("libx265", "p7")]
    [InlineData("h264_nvenc", "medium")]
    [InlineData("hevc_nvenc", "p8")]
    [InlineData("av1_nvenc", "slow")]
    [InlineData("libx265", "fast -an")]
    [InlineData("libx265", null)]
    [InlineData("libvpx-vp9", "fast")]
    public void RejectsIncompatiblePresets(string encoder, string? preset)
    {
        var selected = VideoEncoder.FromName(encoder);
        Assert.NotNull(selected);
        var settings = new VideoSettings(true, selected) { Preset = preset, BitrateKbps = 2500 };

        Assert.Throws<ArgumentException>(() => VideoArguments.Build(settings));
    }

    [Fact]
    public void RejectsNamesOutsideTheEncoderCatalog()
    {
        Assert.Null(VideoEncoder.FromName("other_nvenc"));
        Assert.Null(VideoEncoder.FromName("libx264 -an"));
        Assert.Null(VideoEncoder.FromName("h264"));
        Assert.Null(VideoEncoder.FromName("H.264 (CPU)"));
    }

    [Fact]
    public void RejectsUnsupportedOutputValues()
    {
        var settings = Profile();

        Assert.Throws<ArgumentException>(() => VideoArguments.Build(settings with { Height = 721 }));
        Assert.Throws<ArgumentException>(() => VideoArguments.Build(settings with { FrameRate = 0 }));
        Assert.Throws<ArgumentException>(() => VideoArguments.Build(settings with { BitrateKbps = -1 }));
    }

    [Fact]
    public void RejectsMissingSettings()
    {
        // Supply a null reference to test the public guard.
        Assert.Throws<ArgumentNullException>(() => VideoArguments.Build(null!));
    }

    private static VideoSettings Profile() => new(Reencode: true, Encoder: VideoEncoder.X264)
    {
        Preset = "fast",
        BitrateKbps = 2_500,
    };
}
