using ClipChopper.Configuration;
using ClipChopper.Domain;
using ClipChopper.Editing;
using ClipChopper.Logging;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using FFMpegCore;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests;

public sealed class SaveFolderTests
{
    public SaveFolderTests()
    {
    }

    [Theory]
    [InlineData("""{"UserSettings:Saving:OutputFolder:0":"clips"}""")]
    [InlineData("""{"UserSettings":{"Saving":{"OutputFolder:Path":"clips"}}}""")]
    [InlineData("""{"UserSettings":{"Files":{}},"usersettings":{"Saving":{"OutputFolder":{}}}}""")]
    public void StructuredFolderCannotSelectTheSourceThroughFlatOrMixedCaseKeys(string json)
    {
        using var user = new TestSettingsFolder();
        File.WriteAllText(user.FilePath, json);
        var saved = new SettingsFile(user.Path).LoadAsUser();
        Assert.Null(saved.UserSettings.Saving.OutputFolder);
    }

    [Theory]
    [InlineData("\"VideosClip\"")]
    [InlineData("\"videos\"")]
    [InlineData("\"clips\"")]
    [InlineData("\"\"")]
    [InlineData("false")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"Path":"Videos"}""")]
    [InlineData("""["Desktop"]""")]
    public async Task InvalidSavedFolderNeverRedirectsAnExportToTheRecording(string value)
    {
        using var user = new TestSettingsFolder();
        using var recording = new TestClipFixture(twoAudioTracks: false);
        File.WriteAllText(user.FilePath, $$$"""{"UserSettings":{"Saving":{"OutputFolder":{{{value}}} } } }""");
        var file = new SettingsFile(user.Path);
        var preferences = new AdvancedSavePreferences(file.LoadAsUser(), file);
        var source = VideoFile.FromFile(new FileInfo(recording.ClipPath));
        Assert.NotNull(source);
        using var encoders = new EncoderCheck(user.Path, []);
        using var log = new OperationLog(settingsDirectory: null);
        var export = new ClipExport(source, preferences.Settings, false, encoders, log);
        var range = new EncodingRange(TimeSpan.Zero, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5));
        var streams = new ClipStreams([0], [], [], []);

        var previous = GlobalFFOptions.Current;
        GlobalFFOptions.Configure(new FFOptions { BinaryFolder = TestPaths.FFmpegDirectory });
        try
        {
            var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => export.PreviewAsync(range, streams, null));
            var result = await export.SaveAsync(range, streams, null, null, progress: null, cancellationToken: CancellationToken.None);

            Assert.Contains("folder", failure.Message);
            Assert.Equal(failure.Message, result.Error);
            Assert.Null(result.TrimPath);
            Assert.Equal(source.File.FullName, Assert.Single(Directory.GetFileSystemEntries(source.File.DirectoryName!)));
            Assert.False(preferences.TrySaveAsDefault(preferences.CreateDraft()));
        }
        finally
        {
            GlobalFFOptions.Configure(previous);
        }
    }
}
