using Xunit;

namespace ClipChopper.Compression.Tests;

public sealed class AudioArgumentsTests
{
    public AudioArgumentsTests()
    {
    }

    [Fact]
    public void SilentVideoNeedsNoAudioInput()
    {
        Assert.Equal("-an", AudioArguments.MixToAac(0));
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
