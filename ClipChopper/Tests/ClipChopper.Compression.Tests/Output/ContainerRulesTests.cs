using ClipChopper.Compression.Arguments;
using ClipChopper.Domain;
using ClipChopper.Domain.Media;
using ClipChopper.Domain.Selection;
using Xunit;

namespace ClipChopper.Compression.Tests.Output;

public sealed class ContainerRulesTests
{
    public ContainerRulesTests()
    {
    }

    [Theory]
    [InlineData("libx264", "h264", ".webm")]
    [InlineData("libx265", "hevc", ".webm")]
    [InlineData("h264_nvenc", "h264", ".webm")]
    [InlineData("hevc_nvenc", "hevc", ".webm")]
    [InlineData("av1_nvenc", "av1", ".mov")]
    [InlineData("libvpx-vp9", "vp9", ".mov")]
    public void CopyAndEncodeUseTheSameVideoRules(string encoder, string codec, string rejected)
    {
        // Arrange.
        var selected = VideoEncoder.FromName(encoder);
        Assert.NotNull(selected);
        var profile = new VideoSettings(true, selected)
        {
            BitrateKbps = 1000,
            Preset = selected.DefaultPreset(new VideoPresets("fast", "p4")),
        };

        // Act & Assert.
        foreach (var container in VideoExtension.All)
        {
            var rules = new ContainerRules(container);
            if (container.Suffix == rejected)
            {
                var error = Assert.Throws<InvalidOperationException>(() => VideoArguments.Build(profile, null, null, container));
                Assert.Contains(container.Label, error.Message);
                Assert.Contains(container == VideoExtension.WebM ? "Choose VP9" : "Choose H.264", error.Message);
                Assert.Throws<InvalidOperationException>(() => rules.CheckVideoCopy(codec));
                continue;
            }

            rules.CheckVideoCopy(codec);
            var arguments = VideoArguments.Build(profile, null, null, container);
            Assert.Contains($"-c:v {encoder} ", arguments);
            if (codec == "vp9")
            {
                Assert.Contains("-cpu-used", arguments);
                Assert.DoesNotContain("-preset", arguments);
            }
            if (container == VideoExtension.Mkv)
            {
                Assert.DoesNotContain("-tag:v", arguments);
            }
        }
    }

    [Fact]
    public void WebMAllowsWebVttAndRejectsSubtitlesThatNeedConversion()
    {
        // Arrange.
        var rules = new ContainerRules(VideoExtension.WebM);

        // Act & Assert.
        rules.CheckSubtitleCopy("webvtt");
        Assert.Throws<InvalidOperationException>(() => rules.CheckSubtitleCopy("subrip"));
        Assert.Throws<InvalidOperationException>(() => rules.CheckVideoCopy(null));
    }

    [Theory]
    [InlineData(".mp4", "aac", "wmav2", "aac")]
    [InlineData(".mkv", "wmav2", "unknown", "aac")]
    [InlineData(".mov", "pcm_s16le", "opus", "aac")]
    [InlineData(".webm", "opus", "aac", "libopus")]
    [InlineData(".webm", "vorbis", "mp3", "libopus")]
    public void CopyNeedsCompatibleAudioAndOnlyMixConvertsIt(string suffix, string accepted, string rejected, string encoder)
    {
        // Arrange.
        var container = VideoExtension.FromSuffix(suffix)!.Value;
        var rules = new ContainerRules(container);
        var mix = new AudioSelection(AudioMode.Mix, [1, 3]);

        // Act.
        var error = Assert.Throws<InvalidOperationException>(() => rules.CheckAudioCopy(rejected, canMix: true));
        var arguments = AudioArguments.Build(mix, [1, 2, 3], container);

        // Assert.
        rules.CheckAudioCopy(accepted, canMix: true);
        Assert.Contains(rejected, error.Message);
        Assert.Contains(rules.MixFormat, error.Message);
        Assert.Contains("[0:1][0:3]amix=inputs=2", arguments);
        Assert.EndsWith($"-c:a {encoder}", arguments);
        Assert.Equal("-an", AudioArguments.Build(mix with { StreamIndices = [] }, [1], container));
        Assert.Equal("-an", AudioArguments.Build(AudioSelection.ForProfile(AudioMode.Copy), [], container));
    }
}
