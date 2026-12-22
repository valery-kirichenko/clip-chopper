using ClipChopper.Configuration;
using ClipChopper.Domain.Output;
using ClipChopper.Editing;
using ClipChopper.Editing.Encoding;
using ClipChopper.Logging;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests.Saving;

public sealed class RecentSaveFoldersTests
{
    public RecentSaveFoldersTests()
    {
    }

    [Fact]
    public async Task MissingRecentFolderStaysSelectedAndDoesNotRedirectTheExport()
    {
        using var user = new TestSettingsFolder();
        var file = new SettingsFile(user.Path);
        var preferences = new AdvancedSavePreferences(file.LoadAsUser(), file);
        using var encoders = new EncoderCheck(user.Path, []);
        using var log = new OperationLog(settingsDirectory: null);
        var source = VideoFile.FromFile(new FileInfo(Path.Combine(user.Path, "video.mp4")));
        Assert.NotNull(source);
        var range = new EncodingRange(TimeSpan.Zero, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5));
        var streams = new ClipStreams([0], [], [], []);
        var missing = Directory.CreateDirectory(Path.Combine(user.Path, "Clips"));
        preferences.RecentFolders.Remember(missing.FullName.ToUpperInvariant());
        preferences.RecentFolders.Remember(user.Path);
        preferences.RecentFolders.Remember(missing.FullName + Path.DirectorySeparatorChar);
        missing.Delete();

        Assert.Equal([SaveFolder.FromPath(missing.FullName), SaveFolder.FromPath(user.Path)], preferences.RecentFolders.Paths);
        Assert.True(preferences.RecentFolders.Contains(SaveFolder.FromPath(missing.FullName.ToUpperInvariant())));
        var draft = preferences.CreateDraft();
        draft.SetOutputFolder(preferences.RecentFolders.Paths[0]);
        var export = new ClipExport(source, draft.Settings, false, encoders, log);
        var failure = await Assert.ThrowsAsync<DirectoryNotFoundException>(() => export.PreviewAsync(range, streams, null));
        var result = await export.SaveAsync(range, streams, null, null, progress: null);

        Assert.Contains(missing.FullName, failure.Message);
        Assert.Equal(failure.Message, result.Error);
        Assert.Equal(SaveFolder.FromPath(missing.FullName), draft.Settings.OutputFolder);
        Assert.Null(result.TrimPath);
        Assert.Empty(Directory.GetFileSystemEntries(user.Path));
    }

    [Fact]
    public void RecentChoicesLastUntilResetOrExit()
    {
        using var user = new TestSettingsFolder();
        using var other = new TestSettingsFolder();
        var file = new SettingsFile(user.Path);
        var preferences = new AdvancedSavePreferences(file.LoadAsUser(), file);
        var draft = preferences.CreateDraft();
        draft.SetOutputFolder(preferences.RecentFolders.Remember(other.Path));
        Assert.Equal(SaveFolder.Source, preferences.CreateDraft().Settings.OutputFolder);
        Assert.Empty(new AdvancedSavePreferences(file.LoadAsUser(), file).RecentFolders.Paths);
        Assert.NotEmpty(preferences.RecentFolders.Paths);
        Assert.NotNull(preferences.TryResetPreferences());
        Assert.Empty(preferences.RecentFolders.Paths);
    }
}
