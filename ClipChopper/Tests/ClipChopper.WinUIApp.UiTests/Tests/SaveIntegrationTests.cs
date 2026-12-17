using ClipChopper.Configuration;
using ClipChopper.Domain;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using FFMpegCore;
using Xunit;
using static ClipChopper.WinUIApp.UiTests.Infrastructure.ClipProbe;
using static ClipChopper.WinUIApp.UiTests.Infrastructure.TestClipFixture;

namespace ClipChopper.WinUIApp.UiTests.Tests;

public sealed class SaveIntegrationTests
{
    private readonly AppSettings _settings;

    public SaveIntegrationTests()
    {
        _settings = new SettingsFile(null).Load();
    }

    [DefaultEncoderFact]
    public Task DefaultProfileCutsAndMixesTwoTracksIntoAnHevcShare()
    {
        return CutAndEncodeAsync(_settings.VideoSettings);
    }

    [Fact]
    public Task SoftwareEncoderCutsAndMixesTwoTracksIntoAnHevcShare()
    {
        return CutAndEncodeAsync(_settings.VideoSettings with { Encoder = "libx265", Preset = "ultrafast" });
    }

    private async Task CutAndEncodeAsync(VideoSettings profile)
    {
        using var clip = new TestClipFixture(twoAudioTracks: true);
        var source = clip.ClipPath;
        var trim = Path.ChangeExtension(source, ".cut.mp4");
        var share = Path.ChangeExtension(trim, ".share.mp4");
        var start = TimeSpan.FromMilliseconds(StartMs);
        var stop = TimeSpan.FromMilliseconds(EndMs);
        var audio = new AudioSelection(_settings.AudioSettings.Mode, []);
        var previous = GlobalFFOptions.Current;
        GlobalFFOptions.Configure(new FFOptions { BinaryFolder = TestPaths.FFmpegDirectory });
        try
        {
            await ClipTrimmer.TrimAsync(source, trim, start, stop, [0, 1, 2], _ => { });
            await ShareEncoder.EncodeAsync(source, share, profile, audio, _ => { }, new EncodingRange(start, stop));
        }
        finally
        {
            GlobalFFOptions.Configure(previous);
        }

        using var cut = Probe(trim);
        var streams = cut.RootElement.GetProperty("streams").EnumerateArray();
        var original = Assert.Single(streams, stream => stream.GetProperty("codec_type").GetString() == "video");
        Assert.Equal("h264", original.GetProperty("codec_name").GetString());
        var tracks = streams.Where(stream => stream.GetProperty("codec_type").GetString() == "audio").ToArray();
        Assert.Equal(2, tracks.Length);
        Assert.All(tracks, track => Assert.Equal("aac", track.GetProperty("codec_name").GetString()));
        AssertMarkedDuration(original, 3 * MainWindowPage.FrameToleranceMs);
        Assert.Equal(FirstVideoPacketHash(source, StartMs), FirstVideoPacketHash(trim, 0));

        using var copy = Probe(share);
        var compressed = copy.RootElement.GetProperty("streams").EnumerateArray();
        var video = Assert.Single(compressed, stream => stream.GetProperty("codec_type").GetString() == "video");
        Assert.Equal("hevc", video.GetProperty("codec_name").GetString());
        Assert.Equal("hvc1", video.GetProperty("codec_tag_string").GetString());
        var encoder = video.GetProperty("tags").GetProperty("encoder").GetString();
        Assert.EndsWith($" {profile.Encoder}", encoder);
        AssertMarkedDuration(video, MainWindowPage.FrameToleranceMs);
        var mix = Assert.Single(compressed, stream => stream.GetProperty("codec_type").GetString() == "audio");
        Assert.Equal("aac", mix.GetProperty("codec_name").GetString());
        AssertAudioTones(share, includeFirstTrack: true);
    }
}
