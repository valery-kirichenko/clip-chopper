using ClipChopper.Compression.Arguments;
using ClipChopper.Domain.Selection;
using Xunit;

namespace ClipChopper.Compression.Tests.Arguments;

public sealed class AudioArgumentsTests
{
    public AudioArgumentsTests()
    {
    }

    [Fact]
    public void SelectionUsesStreamIdsEvenWhenVideoAndSubtitlesSeparateTheTracks()
    {
        var selection = new AudioSelection(AudioMode.Selected, [5, 2]);

        var options = AudioArguments.Build(selection, [1, 2, 5]);

        Assert.Contains("-map 0:2", options);
        Assert.Contains("-map 0:5", options);
        Assert.DoesNotContain("-map 0:1", options);
        Assert.DoesNotContain("-map 0:a", options);
        Assert.Contains("-c:a copy", options);
    }

    [Fact]
    public void MixUsesOnlyDistinctSelectedStreamIdsInSourceOrder()
    {
        var selection = new AudioSelection(AudioMode.Mix, [5, 1, 5]);

        var options = AudioArguments.Build(selection, [1, 2, 5]);

        Assert.Equal("-filter_complex \"[0:1][0:5]amix=inputs=2:duration=longest[mix]\" -map \"[mix]\" -c:a aac", options);
    }

    [Fact]
    public void MixWithOneOrNoSelectedTracksNeverAddsOtherAudio()
    {
        int[] streams = [1, 2, 5];
        var selection = new AudioSelection(AudioMode.Mix, [5]);

        Assert.Equal("-map 0:5 -c:a aac", AudioArguments.Build(selection, streams));
        Assert.Equal("-an", AudioArguments.Build(selection with { StreamIndices = [] }, streams));
    }

    [Theory]
    [InlineData(AudioMode.Selected)]
    [InlineData(AudioMode.Mix)]
    public void RejectsAStreamOutsideTheCurrentAudioList(AudioMode mode)
    {
        var selection = new AudioSelection(mode, [1, 3]);

        Assert.Throws<InvalidOperationException>(() => AudioArguments.Build(selection, [1, 2]));
    }

    [Fact]
    public void SwitchingAwayFromSelectionUsesAllTracks()
    {
        var selection = new AudioSelection(AudioMode.Selected, [2]);
        int[] streams = [1, 2];

        Assert.Contains("-map 0:a -c:a copy", AudioArguments.Build(selection with { Mode = AudioMode.Copy }, streams));
        Assert.Contains("amix=inputs=2", AudioArguments.Build(AudioSelection.ForProfile(AudioMode.Mix), streams));
        Assert.Equal("-an", AudioArguments.Build(selection with { StreamIndices = [] }, streams));
    }

    [Fact]
    public void SilentVideoNeedsNoAudioInput()
    {
        Assert.Equal("-an", AudioArguments.Build(new AudioSelection(AudioMode.Copy, []), []));
        Assert.Equal("-an", AudioArguments.Build(new AudioSelection(AudioMode.Mix, []), []));
    }

    [Fact]
    public void SingleTrackEncodesDirectlyWithoutAMixer()
    {
        var options = AudioArguments.MixToAac(1);

        Assert.Contains("-map 0:a:0", options);
        Assert.Contains("-c:a aac", options);
        Assert.DoesNotContain("amix", options);
    }

    [Fact]
    public void MixesEveryTrackAndKeepsAudioUntilTheLongestInputEnds()
    {
        var options = AudioArguments.MixToAac(3);

        Assert.Contains("[0:a:0][0:a:1][0:a:2]amix=inputs=3:duration=longest", options);
        Assert.Contains("-c:a aac", options);
        Assert.DoesNotContain("-map 0:a", options);
    }
}
