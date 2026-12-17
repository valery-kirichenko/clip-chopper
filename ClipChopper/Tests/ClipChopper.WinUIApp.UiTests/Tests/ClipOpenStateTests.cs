using ClipChopper.Editing;
using ClipChopper.Domain;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests;

public sealed class ClipOpenStateTests
{
    public ClipOpenStateTests()
    {
    }

    [Fact]
    public void SelectionUsesOnlyTheFinalExtensionAndIgnoresCase()
    {
        var source = new FileInfo("game.part.Mp4");
        var video = VideoFile.FromFile(source);
        Assert.NotNull(video);
        Assert.Equal(source.Name, video.Name);
        Assert.Equal(VideoExtension.Mp4, video.Extension);
        Assert.Null(VideoFile.FromFile(new FileInfo("game.mp4.txt")));
    }

    [Fact]
    public void SelectingAnotherClipClearsThePreviousRangeBeforePlaybackStarts()
    {
        var clip = new ClipOpenState();
        clip.Select(VideoFile.FromFile(new FileInfo("first.mp4")));
        clip.StartRange(100).Start = 30;

        clip.Select(VideoFile.FromFile(new FileInfo("second.mp4")));

        Assert.Null(clip.Range);
    }

    [Fact]
    public async Task IgnoresLateMetadataAfterReopeningTheSameFile()
    {
        var clip = new ClipOpenState();
        var first = VideoFile.FromFile(new FileInfo("first.mp4"));
        var pending = new TaskCompletionSource<AudioTrackMetadata[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        var visible = new List<AudioTrackMetadata>();
        clip.Select(first);
        clip.StartRange(100);
        var delayed = clip.LoadAudioTracksAsync(pending.Task, visible.AddRange);

        clip.Select(VideoFile.FromFile(new FileInfo("second.mp4")));
        clip.StartRange(200);
        clip.Select(first);
        var current = clip.StartRange(100);
        var track = new AudioTrackMetadata("Current", null, null);
        await clip.LoadAudioTracksAsync(Task.FromResult(new[] { track }), visible.AddRange);
        current.Start = 25;

        pending.SetResult([new AudioTrackMetadata("Old", null, null)]);
        await delayed;

        Assert.Same(track, Assert.Single(visible));
        Assert.Same(current, clip.Range);
        Assert.Equal(25, current.Start);
    }
}
