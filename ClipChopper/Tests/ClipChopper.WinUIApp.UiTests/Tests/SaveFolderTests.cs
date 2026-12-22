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

    [Fact]
    public void OnlyAnExplicitDefaultChangesTheFolderForTheNextRecording()
    {
        using var user = new TestSettingsFolder();
        using var other = new TestSettingsFolder();
        var file = new SettingsFile(user.Path);
        var preferences = new AdvancedSavePreferences(file.LoadAsUser(), file);
        SaveFolder[] choices = [SaveFolder.SourceClips, SaveFolder.Videos, SaveFolder.VideosClips, SaveFolder.Desktop, SaveFolder.Source];
        foreach (var choice in choices)
        {
            var draft = preferences.CreateDraft();
            draft.SetOutputFolder(choice);
            Assert.True(preferences.TrySaveAsDefault(draft));
            draft.SetOutputFolder(SaveFolder.FromPath(other.Path));

            Assert.Equal(choice, preferences.CreateDraft().Settings.OutputFolder);
            Assert.Equal(choice, file.LoadAsUser().UserSettings.Saving.OutputFolder);
        }
    }

    [Fact]
    public void WindowsFoldersFollowTheCurrentUser()
    {
        var videos = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        if (videos.Length == 0)
        {
            Assert.Throws<DirectoryNotFoundException>(() => SaveFolder.Videos.Resolve(null));
            Assert.Throws<DirectoryNotFoundException>(() => SaveFolder.VideosClips.Resolve(null));
        }
        else
        {
            Assert.Equal(videos, SaveFolder.Videos.Resolve(null));
            Assert.Equal(Path.Combine(videos, "Clips"), SaveFolder.VideosClips.Resolve(null));
        }

        if (desktop.Length == 0)
        {
            Assert.Throws<DirectoryNotFoundException>(() => SaveFolder.Desktop.Resolve(null));
        }
        else
        {
            Assert.Equal(desktop, SaveFolder.Desktop.Resolve(null));
        }
    }

    [Fact]
    public async Task FileAtTheClipsPathBlocksPreviewAndSaveWithoutOverwritingIt()
    {
        using var folder = new TestSettingsFolder();
        var file = new SettingsFile(null);
        var draft = new AdvancedSavePreferences(file.LoadAsUser(), file).CreateDraft();
        draft.SetOutputFolder(SaveFolder.SourceClips);
        var source = VideoFile.FromFile(new FileInfo(Path.Combine(folder.Path, "video.mp4")));
        Assert.NotNull(source);
        var clips = Path.Combine(folder.Path, "Clips");
        const string contents = "Keep this file";
        File.WriteAllText(clips, contents);
        using var encoders = new EncoderCheck(folder.Path, []);
        using var log = new OperationLog(settingsDirectory: null);
        var export = new ClipExport(source, draft.Settings, false, encoders, log);
        var range = new EncodingRange(TimeSpan.Zero, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5));
        var streams = new ClipStreams([0], [], [], []);

        var failure = await Assert.ThrowsAsync<DirectoryNotFoundException>(() => export.PreviewAsync(range, streams, null));
        var result = await export.SaveAsync(range, streams, null, null, progress: null, cancellationToken: CancellationToken.None);

        Assert.Contains(clips, failure.Message);
        Assert.Equal(failure.Message, result.Error);
        Assert.Equal(clips, Assert.Single(Directory.GetFileSystemEntries(folder.Path)));
        Assert.Equal(contents, File.ReadAllText(clips));
    }

    [Fact]
    public async Task SourceClipsFollowsEachRecordingAndOnlySaveCreatesTheFolder()
    {
        using var user = new TestSettingsFolder();
        using var clip = new TestClipFixture(twoAudioTracks: false);
        using var other = new TestSettingsFolder();
        File.WriteAllText(user.FilePath, """{"UserSettings":{"Saving":{"OutputFolder":"SourceClips"}}}""");
        var file = new SettingsFile(user.Path);
        var preferences = new AdvancedSavePreferences(file.LoadAsUser(), file);
        using var encoders = new EncoderCheck(TestPaths.FFmpegDirectory, []);
        using var log = new OperationLog(settingsDirectory: null);
        var range = new EncodingRange(TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(7), TimeSpan.FromSeconds(10));
        var streams = new ClipStreams([0], [1], [], []);
        var copy = Path.Combine(other.Path, clip.FileName);
        File.Copy(clip.ClipPath, copy);
        var previous = GlobalFFOptions.Current;
        GlobalFFOptions.Configure(new FFOptions { BinaryFolder = TestPaths.FFmpegDirectory });
        try
        {
            foreach (var path in new[] { clip.ClipPath, copy })
            {
                var source = VideoFile.FromFile(new FileInfo(path));
                Assert.NotNull(source);
                var export = new ClipExport(source, preferences.Settings, false, encoders, log);
                var clips = Path.Combine(source.File.DirectoryName!, "Clips");
                var preview = await export.PreviewAsync(range, streams, null);
                Assert.Equal(Path.Combine(clips, $"Trimmed {clip.FileName}"), preview.TrimPath);
                Assert.False(Directory.Exists(clips));

                var save = export.SaveAsync(range, streams, null, null, progress: null, cancellationToken: CancellationToken.None);
                var saved = await RunSafety.WaitForSaveAsync(save);
                Assert.Null(saved.Error);
                Assert.Equal(preview.TrimPath, saved.TrimPath);
                Assert.Equal(saved.TrimPath, Assert.Single(Directory.GetFiles(clips)));
            }
        }
        finally
        {
            GlobalFFOptions.Configure(previous);
        }
    }
}
