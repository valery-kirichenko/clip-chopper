using ClipChopper.Domain;
using Xunit;

namespace ClipChopper.Compression.Tests;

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
    public void RejectsAStreamOutsideTheCurrentAudioList()
    {
        var selection = new AudioSelection(AudioMode.Selected, [1, 3]);

        Assert.Throws<InvalidOperationException>(() => AudioArguments.Build(selection, [1, 2]));
    }

    [Fact]
    public void SwitchingAwayFromSelectionUsesAllTracks()
    {
        var selection = new AudioSelection(AudioMode.Selected, [2]);
        int[] streams = [1, 2];

        Assert.Contains("-map 0:a -c:a copy", AudioArguments.Build(selection with { Mode = AudioMode.Copy }, streams));
        Assert.Contains("amix=inputs=2", AudioArguments.Build(selection with { Mode = AudioMode.Mix }, streams));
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
