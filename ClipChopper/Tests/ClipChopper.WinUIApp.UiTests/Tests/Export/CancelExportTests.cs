using System.Text.Json;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using FlaUI.Core.Tools;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests.Export;

[Collection("UI")]
public sealed class CancelExportTests
{
    public CancelExportTests()
    {
    }

    [UiTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void CancelKeepsFinishedFilesAndAllowsAnotherSave(bool separate)
    {
        using var settings = new TestSettingsFolder();
        using var output = new TestSettingsFolder();
        using var clip = new TestClipFixture();
        const string next = "another.mp4";
        if (separate)
        {
            clip.CopyClipAs(next);
        }
        File.WriteAllText(settings.FilePath, JsonSerializer.Serialize(new
        {
            UserSettings = new { Saving = new { OutputFolder = output.Path, SaveHistoryEnabled = true } },
            ShareSettings = new { SeparateFile = separate },
            NamingSettings = new { TrimTemplate = "cut", ShareTemplate = "share" },
            VideoSettings = new { Reencode = true, Encoder = "libx264", Preset = "slow", Height = 1080 },
        }));
        using var app = clip.OpenInAppWithSettings(settings.Path);
        var trim = Path.Combine(output.Path, "cut.mp4");
        var share = Path.Combine(output.Path, "share.mp4");
        app.Page.SaveButton.Patterns.Invoke.Pattern.Invoke();

        // Wait for the MP4 stage so that any trim has already reached its final path.
        var cancel = Retry.WhileNull(
            () => (!separate || File.Exists(trim)) &&
                app.Window.FindFirstDescendant(f => f.ByAutomationId("ExportLabel"))?.Properties.Name.ValueOrDefault?.Contains("Encoding") == true
                ? app.Window.FindFirstDescendant(f => f.ByAutomationId("CancelExport"))
                : null,
            UiTiming.Timeout, UiTiming.PollInterval, throwOnTimeout: true, ignoreException: true
        ).Result;
        Assert.NotNull(cancel);
        if (separate)
        {
            app.Page.SelectFile(next);
            app.Page.WaitUntilAudioTracksLoaded(UiTiming.Timeout);
        }
        cancel.Patterns.Invoke.Pattern.Invoke();
        Retry.WhileFalse(() => app.Page.SaveButton.IsEnabled, UiTiming.Timeout, UiTiming.PollInterval, throwOnTimeout: true);

        Assert.Null(app.Window.FindFirstDescendant(f => f.ByAutomationId("CancelExport")));
        var notice = app.Window.FindFirstDescendant(f => f.ByAutomationId("ExportNotice"));
        Assert.NotNull(notice);
        Assert.Contains("cancelled", notice.Name, StringComparison.OrdinalIgnoreCase);
        if (separate)
        {
            Assert.Contains(clip.FileName, notice.Name);
            Assert.Contains(Path.GetFileName(trim), notice.Name);
            Assert.Equal(trim, Assert.Single(SavedOutput.Read(settings.Path)).Output);
            Assert.Equal(trim, Assert.Single(Directory.GetFiles(output.Path, "*.mp4")));
        }
        else
        {
            Assert.Empty(Directory.GetFiles(output.Path));
            Assert.False(File.Exists(SavedOutput.HistoryPath(settings.Path)));
        }

        app.Page.SaveButton.Patterns.Invoke.Pattern.Invoke();
        Retry.WhileFalse(
            () => File.Exists(share) && app.Page.SaveButton.IsEnabled,
            TimeSpan.FromSeconds(45), UiTiming.PollInterval, throwOnTimeout: true
        );
        Assert.Null(app.Window.FindFirstDescendant(f => f.ByAutomationId("ExportNotice")));
        Assert.Equal(share, SavedOutput.Read(settings.Path).Last().Output);
    }
}
