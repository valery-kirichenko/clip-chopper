using ClipChopper.Domain.Media;
using ClipChopper.Editing;
using ClipChopper.Editing.Playback;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests.Editor;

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
    public async Task LateMetadataDoesNotPostToTheClosedContext()
    {
        var clip = new ClipOpenState();
        var pending = new TaskCompletionSource<AudioTrackMetadata[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        var context = new ClosedSynchronizationContext();
        var previous = SynchronizationContext.Current;
        Task<AudioTrackNames> loading;
        try
        {
            SynchronizationContext.SetSynchronizationContext(context);
            loading = clip.LoadAudioTracksAsync(pending.Task, [1]);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }

        pending.SetResult([new("Game", null, null)]);
        await loading;

        Assert.Equal(0, context.Posts);
        Assert.Equal("Audio Track 1", Assert.Single(clip.AudioTracks).Name);
    }

    [Fact]
    public async Task MixCanSelectTheSupportedStreamsBeforeTheirNamesArrive()
    {
        var clip = new ClipOpenState();
        clip.Select(VideoFile.FromFile(new FileInfo("game.mp4")));
        var pending = new TaskCompletionSource<AudioTrackMetadata[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        var loading = clip.LoadAudioTracksAsync(pending.Task, [null, 3, 5]);

        Assert.Equal([1, 2], clip.AudioTracks.Select(track => track.PlayerIndex));
        Assert.Equal([3, 5], clip.AudioTracks.Select(track => track.StreamIndex));
        Assert.Equal(["Audio Track 1", "Audio Track 2"], clip.AudioTracks.Select(track => track.Name));
        var chosen = clip.AudioTracks[1];
        pending.SetResult([new(null, null, null), new("Game", null, null), new("Mic", null, null)]);
        var names = await loading;

        Assert.Equal("Audio Track 2", chosen.Name);
        Assert.True(names.TryApply());
        Assert.Same(chosen, clip.AudioTracks[1]);
        Assert.Equal("Game", clip.AudioTracks[0].Name);
        Assert.Equal("Mic", chosen.Name);
    }

    [Fact]
    public async Task SelectionCanChangeWhileTrackNamesWaitForTheUiThread()
    {
        var clip = new ClipOpenState();
        clip.Select(VideoFile.FromFile(new FileInfo("first.mp4")));
        AudioTrackMetadata[] oldTracks = [new("Old", null, null)];
        var queued = await clip.LoadAudioTracksAsync(Task.FromResult(oldTracks), [1]);

        clip.Select(VideoFile.FromFile(new FileInfo("second.mp4")));
        var current = await clip.LoadAudioTracksAsync(Task.FromResult(Array.Empty<AudioTrackMetadata>()), [2]);

        Assert.True(current.TryApply());
        Assert.False(queued.TryApply());
        Assert.Equal("Audio Track 1", Assert.Single(clip.AudioTracks).Name);
    }

    [Fact]
    public async Task IgnoresLateMetadataAfterReopeningTheSameFile()
    {
        var clip = new ClipOpenState();
        var first = VideoFile.FromFile(new FileInfo("first.mp4"));
        clip.Select(first);
        clip.StartRange(100);
        var pending = new TaskCompletionSource<AudioTrackMetadata[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        var delayed = clip.LoadAudioTracksAsync(pending.Task, [1]);

        clip.Select(VideoFile.FromFile(new FileInfo("second.mp4")));
        clip.StartRange(200);
        clip.Select(first);
        var current = clip.StartRange(100);
        var track = new AudioTrackMetadata("Current", null, null);
        var skipped = new AudioTrackMetadata("Unsupported", null, null);
        var names = await clip.LoadAudioTracksAsync(Task.FromResult(new[] { skipped, track }), [null, 3]);
        Assert.True(names.TryApply());
        current.Start = 25;

        pending.SetResult([new AudioTrackMetadata("Old", null, null)]);
        var oldNames = await delayed;

        Assert.False(oldNames.TryApply());
        var visible = Assert.Single(clip.AudioTracks);
        Assert.Equal(track.Name, visible.Name);
        Assert.Equal(1, visible.PlayerIndex);
        Assert.Equal(3, visible.StreamIndex);
        Assert.Same(current, clip.Range);
        Assert.Equal(25, current.Start);

        clip.Select(null);
        Assert.Empty(clip.AudioTracks);
    }
}
