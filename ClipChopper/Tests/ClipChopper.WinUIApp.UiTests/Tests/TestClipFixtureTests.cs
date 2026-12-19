using ClipChopper.Configuration;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests;

[Collection("UI")]
public sealed class TestClipFixtureTests
{
    public TestClipFixtureTests()
    {
    }

    [UiFact]
    public void RemovesItsFolderWhenFfmpegFails()
    {
        var foldersBefore = ListFixtureFolders();
        var missingFfmpeg = Path.Combine(Path.GetTempPath(), TestClipFixture.FolderPrefix + "no-ffmpeg", AppConstants.FFmpegExecutable);

        Assert.ThrowsAny<Exception>(() => new TestClipFixture(missingFfmpeg, twoAudioTracks: false, ".mp4", "aac", cameraData: false));

        Assert.Equal(foldersBefore, ListFixtureFolders());
    }

    private static string[] ListFixtureFolders()
    {
        return Directory.GetDirectories(Path.GetTempPath(), TestClipFixture.FolderPrefix + "*").Order().ToArray();
    }
}
