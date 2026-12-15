using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests;

public sealed class ClipOpenStateTests
{
    public ClipOpenStateTests()
    {
    }

    [Fact]
    public void SelectingAnotherClipClearsThePreviousRangeBeforePlaybackStarts()
    {
        var clip = new ClipOpenState();
        clip.Select(new FileInfo("first.mp4"));
        clip.StartRange(100).Start = 30;

        clip.Select(new FileInfo("second.mp4"));

        Assert.Null(clip.Range);
    }

    [Fact]
    public async Task IgnoresLateMetadataAfterReopeningTheSameFile()
    {
        var clip = new ClipOpenState();
        var first = new FileInfo("first.mp4");
        var pending = new TaskCompletionSource<AudioTrackMetadata[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        var visible = new List<AudioTrackMetadata>();
        clip.Select(first);
        clip.StartRange(100);
        var delayed = clip.LoadAudioTracksAsync(pending.Task, visible.AddRange);

        clip.Select(new FileInfo("second.mp4"));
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
