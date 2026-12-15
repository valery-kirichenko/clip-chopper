using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests;

public sealed class AudioTrackLabelTests
{
    public AudioTrackLabelTests()
    {
    }

    [Fact]
    public void UsesFirstNumberWithoutMetadata()
    {
        Assert.Equal("Audio Track 1", AudioTrackLabel.Get([], streamIndex: 0, trackNumber: 1));
    }

    [Fact]
    public void FallsBackWhenTheSecondStreamHasNoMetadata()
    {
        AudioTrackMetadata[] tracks = [new("Game", null, null)];

        Assert.Equal("Audio Track 2", AudioTrackLabel.Get(tracks, streamIndex: 1, trackNumber: 2));
    }

    [Fact]
    public void PreservesNamesTitlesAndLanguages()
    {
        const string name = "Game";
        const string title = "Commentary";
        AudioTrackMetadata[] tracks =
        [
            new(name, title, "English"),
            new(" ", $"SoundHandle / {title} ", null),
            new(null, null, "French"),
        ];

        Assert.Equal(name, AudioTrackLabel.Get(tracks, streamIndex: 0, trackNumber: 1));
        Assert.Equal(title, AudioTrackLabel.Get(tracks, streamIndex: 1, trackNumber: 2));
        Assert.Equal("Audio Track 3 (French)", AudioTrackLabel.Get(tracks, streamIndex: 2, trackNumber: 3));
    }

    [Fact]
    public void UsesTheVisibleTrackNumberAfterASkippedStream()
    {
        AudioTrackMetadata[] tracks = [new("Skipped", null, null), new(null, null, null)];

        Assert.Equal("Audio Track 1", AudioTrackLabel.Get(tracks, streamIndex: 1, trackNumber: 1));
    }
}
