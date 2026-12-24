using System.Diagnostics;
using System.Text.Json;
using ClipChopper.Configuration;
using ClipChopper.Domain.Output;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using FlaUI.Core.Tools;
using Xunit;
using static ClipChopper.WinUIApp.UiTests.Infrastructure.ClipProbe;
using static ClipChopper.WinUIApp.UiTests.Infrastructure.TestClipFixture;

namespace ClipChopper.WinUIApp.UiTests.Tests.Saving;

[Collection("UI")]
public sealed class QuickSaveTests
{
    public QuickSaveTests()
    {
    }

    [UiFact]
    public void ConvertedProfileSavesBothFilesAndResetRestoresOneTrimAfterRestart()
    {
        // Arrange.
        using var settings = new TestSettingsFolder();
        using var output = new TestSettingsFolder();
        using var clip = new TestClipFixture(twoAudioTracks: true);
        const int height = 480;
        var oldProfile = Path.Combine(settings.Path, "2.2.json");
        File.WriteAllText(oldProfile, JsonSerializer.Serialize(new
        {
            UserSettings = new { OutputFolder = output.Path, OutputExtension = ".mkv" },
            NamingSettings = new { TrimTemplate = "Cut", ShareTemplate = "Send" },
            ShareSettings = new { SeparateFile = true, UseTrimmedFile = true },
            VideoSettings = new { Reencode = true, Encoder = "libx264", Preset = "ultrafast", Height = height },
            AudioSettings = new { Mode = "Copy" },
        }));
        var script = Path.GetFullPath(@"..\..\Scripts\Convert-UserSettings.ps1", TestPaths.TestProjectDir);
        var convert = new ProcessStartInfo("pwsh")
        {
            ArgumentList =
            {
                "-NoProfile", "-NonInteractive", "-File", script,
                "-Path", oldProfile, "-Destination", settings.FilePath,
            },
        };

        // Act & Assert.
        var conversion = MediaTool.Run(convert, "convert the 2.2 profile", UiTiming.Timeout);
        Assert.True(conversion.ExitCode == 0, conversion.Error);
        using (var app = clip.OpenInAppWithSettings(settings.Path))
        {
            app.Page.MarkRange(StartMs, EndMs);
            var main = Path.Combine(output.Path, "Send.mp4");
            SaveAndWait(app, main);
            using var trim = Probe(Path.Combine(output.Path, "Cut.mkv"));
            var original = trim.RootElement.GetProperty("streams").EnumerateArray();
            Assert.Equal(["video", "audio", "audio"], original.Select(stream => stream.GetProperty("codec_type").GetString()));
            using var encoded = Probe(main);
            var streams = encoded.RootElement.GetProperty("streams").EnumerateArray();
            var video = Assert.Single(streams, stream => stream.GetProperty("codec_type").GetString() == "video");
            Assert.Equal(height, video.GetProperty("height").GetInt32());
            AssertMarkedDuration(video, MainWindowPage.FrameToleranceMs);
            Assert.Equal(2, streams.Count(stream => stream.GetProperty("codec_type").GetString() == "audio"));

            var page = app.OpenSettings();
            page.Invoke("ResetPreferences");
            page.Invoke("ConfirmReset");
            Retry.WhileFalse(
                () => page.Find("ResetStatus").Name == "Settings restored.",
                UiTiming.Timeout,
                UiTiming.PollInterval,
                throwOnTimeout: true
            );
            Assert.True(app.CloseMainWindow());
        }

        using var restarted = clip.OpenInAppWithSettings(settings.Path);
        var source = Path.GetDirectoryName(clip.ClipPath)!;
        var single = Path.Combine(source, $"Trimmed {clip.FileName}");
        SaveAndWait(restarted, single);
        Assert.Equal(single, Assert.Single(Directory.GetFiles(source).Except([clip.ClipPath])));
        Assert.Equal(2, Directory.GetFiles(output.Path).Length);
        Assert.False(File.Exists(SavedOutput.HistoryPath(settings.Path)));
    }

    [UiTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void SaveAndSaveAsLeaveHistoryAloneByDefaultAndAfterTurningItOff(bool upgrade)
    {
        using var settings = new TestSettingsFolder();
        using var folder = new TestSettingsFolder();
        using var clip = new TestClipFixture(twoAudioTracks: false);
        var history = SavedOutput.HistoryPath(settings.Path);
        const string earlier = "{\"ClipChopper\":2,\"Output\":\"earlier.mp4\"}\n";
        if (!upgrade)
        {
            var file = new SettingsFile(settings.Path);
            var preferences = new AdvancedSavePreferences(file.LoadAsUser(), file);
            Assert.True(preferences.TrySetHistoryEnabled(false));
            File.WriteAllText(history, earlier);
        }

        using var app = clip.OpenInAppWithSettings(settings.Path);
        var source = Path.GetDirectoryName(clip.ClipPath)!;
        SaveAndWait(app, Path.Combine(source, $"Trimmed {clip.FileName}"));
        Assert.Single(Directory.GetFiles(source).Except([clip.ClipPath]));
        var picked = Path.Combine(folder.Path, "chosen.mp4");
        app.OpenPicker(PickerButton.SaveClip).SaveAs(picked);
        WaitForSave(app, picked);

        Assert.False(File.Exists(SavedOutput.HistoryPath(source)));
        Assert.Equal(picked, Assert.Single(Directory.GetFiles(folder.Path)));
        if (upgrade)
        {
            Assert.False(File.Exists(history));
        }
        else
        {
            Assert.Equal(earlier, File.ReadAllText(history));
        }
    }

    [UiFact]
    [Trait("Category", "Smoke")]
    public void FirstSaveCopiesOneMarkedTrimAndSaveAsKeepsBothTracks()
    {
        using var settings = new TestSettingsFolder();
        using var clip = new TestClipFixture(twoAudioTracks: true, extension: ".mov");
        var earlier = clip.CopyClipAs($"Trimmed {clip.FileName}");
        var original = File.ReadAllBytes(clip.ClipPath);
        var folder = Path.GetDirectoryName(clip.ClipPath)!;
        var trim = Path.ChangeExtension(earlier, null) + " (1).mov";
        var picked = Path.Combine(folder, "chosen.mov");
        using var app = clip.OpenInAppWithSettings(settings.Path);
        app.Page.MarkRange(StartMs, EndMs);

        SaveAndWait(app, trim);
        Assert.Equal(trim, Assert.Single(Directory.GetFiles(folder).Except([clip.ClipPath, earlier])));
        app.OpenPicker(PickerButton.SaveClip).SaveAs(picked);
        WaitForSave(app, picked);

        Assert.Equal(picked, Assert.Single(Directory.GetFiles(folder).Except([clip.ClipPath, earlier, trim])));
        Assert.Equal(original, File.ReadAllBytes(earlier));
        Assert.Equal(original, File.ReadAllBytes(clip.ClipPath));
        var packet = FirstVideoPacketHash(clip.ClipPath, StartMs);
        foreach (var path in new[] { trim, picked })
        {
            using var output = Probe(path);
            var streams = output.RootElement.GetProperty("streams").EnumerateArray();
            var video = Assert.Single(streams, stream => stream.GetProperty("codec_type").GetString() == "video");
            AssertMarkedDuration(video, 3 * MainWindowPage.FrameToleranceMs);
            Assert.Equal(packet, FirstVideoPacketHash(path, 0));
            Assert.Equal(2, streams.Count(stream => stream.GetProperty("codec_type").GetString() == "audio"));
            AssertAudioTones(path, 0, 440);
            AssertAudioTones(path, 1, 880);
        }
    }

    [UiFact]
    [Trait("Category", "Smoke")]
    public void SaveKeepsTheMarkedTrimAndShareBesideTheSourceWithoutReplacingAnEarlierClip()
    {
        using var settings = new TestSettingsFolder();
        using var clip = new TestClipFixture(twoAudioTracks: true);
        var options = new
        {
            UserSettings = new { Editor = new { StartupVolume = 0 } },
            VideoSettings = new { Reencode = true, Encoder = "libx264", Preset = "ultrafast" },
        };
        File.WriteAllText(settings.FilePath, JsonSerializer.Serialize(options));
        var existing = clip.CopyClipAs($"Trimmed {clip.FileName}");
        var source = File.ReadAllBytes(clip.ClipPath);
        var trim = Path.ChangeExtension(existing, null) + " (1).mp4";
        var created = File.GetCreationTime(clip.ClipPath);
        var copy = Path.Combine(Path.GetDirectoryName(trim)!, $"Converted_{created:HHmm_dd_MM_yyyy}.mp4");
        using var app = clip.OpenInAppWithSettings(settings.Path);
        app.Page.MarkRange(StartMs, EndMs);

        SaveAndWait(app, copy);

        Assert.Equal(source, File.ReadAllBytes(clip.ClipPath));
        Assert.Equal(source, File.ReadAllBytes(existing));
        using var trimmed = Probe(trim);
        var streams = trimmed.RootElement.GetProperty("streams").EnumerateArray();
        var video = Assert.Single(streams, stream => stream.GetProperty("codec_type").GetString() == "video");
        AssertMarkedDuration(video, 3 * MainWindowPage.FrameToleranceMs);
        Assert.Equal(FirstVideoPacketHash(clip.ClipPath, StartMs), FirstVideoPacketHash(trim, 0));
        Assert.Equal(2, streams.Count(stream => stream.GetProperty("codec_type").GetString() == "audio"));

        using var share = Probe(copy);
        var compressed = share.RootElement.GetProperty("streams").EnumerateArray();
        var shareVideo = Assert.Single(compressed, stream => stream.GetProperty("codec_type").GetString() == "video");
        AssertMarkedDuration(shareVideo, MainWindowPage.FrameToleranceMs);
        AssertAudioTones(copy, includeFirstTrack: true);
    }

    [UiTheory]
    [InlineData(".mp4")]
    [InlineData(".mov")]
    public void MovWithTimecodeKeepsVideoAndBothAudioTracks(string extension)
    {
        using var settings = new TestSettingsFolder();
        using var clip = new TestClipFixture(FFmpegPath, twoAudioTracks: true, extension: ".mov", cameraData: true);
        using var source = Probe(clip.ClipPath);
        var input = source.RootElement.GetProperty("streams").EnumerateArray();
        Assert.Contains(input, stream => stream.GetProperty("codec_tag_string").GetString() == "tmcd");
        Assert.Contains(input, stream => stream.GetProperty("codec_tag_string").GetString() == "gpmd");
        var options = new
        {
            UserSettings = new { Saving = new { OutputExtension = extension } },
            VideoSettings = new { Reencode = false },
        };
        File.WriteAllText(settings.FilePath, JsonSerializer.Serialize(options));
        using var app = clip.OpenInAppWithSettings(settings.Path);
        app.Page.MarkRange(StartMs, EndMs);
        var directory = Path.GetDirectoryName(clip.ClipPath) ?? throw new InvalidOperationException("Missing source folder.");
        var trim = Path.Combine(directory, Path.ChangeExtension($"Trimmed {clip.FileName}", extension));

        SaveAndWait(app, trim);

        using var output = Probe(trim);
        var streams = output.RootElement.GetProperty("streams").EnumerateArray();
        var video = Assert.Single(streams, stream => stream.GetProperty("codec_type").GetString() == "video");
        Assert.Equal("h264", video.GetProperty("codec_name").GetString());
        var audio = streams.Where(stream => stream.GetProperty("codec_type").GetString() == "audio").ToArray();
        Assert.Equal(2, audio.Length);
        Assert.All(audio, track => Assert.Equal("aac", track.GetProperty("codec_name").GetString()));
        Assert.Contains(streams, stream => stream.GetProperty("codec_tag_string").GetString() == "tmcd");
        Assert.Contains(streams, stream => stream.GetProperty("codec_tag_string").GetString() == "gpmd");
    }

    [UiFact]
    public void AdvancedSaveExportsThePreviewOnceWhileQuickSaveKeepsItsProfile()
    {
        using var settings = new TestSettingsFolder();
        using var clip = new TestClipFixture(twoAudioTracks: false);
        File.WriteAllText(settings.FilePath, """
            {"VideoSettings":{"Reencode":false},"NamingSettings":{"TrimTemplate":"Quick"}}
            """);
        var directory = Path.GetDirectoryName(clip.ClipPath)!;
        using var app = clip.OpenInAppWithSettings(settings.Path);
        var advanced = app.OpenAdvancedSave();
        advanced.SelectTab("Output");
        Assert.Equal("Quick", advanced.SelectedVideoValue("TrimStem"));
        advanced.SelectVideoValue("TrimStem", "Highlights");
        advanced.SelectVideoValue("FileTypes", "MKV");
        advanced.SelectTab("Preview");
        const string once = "Highlights.mkv";
        Assert.Equal(once, advanced.WaitForText("TrimName"));
        SaveAndWait(app, Path.Combine(directory, "Quick.mp4"));
        advanced.Save();
        WaitForSave(app, Path.Combine(directory, once));

        SaveAndWait(app, Path.Combine(directory, "Quick (1).mp4"));
        Assert.Single(Directory.GetFiles(directory, "*.mkv"));
        var saved = new SettingsFile(settings.Path).LoadAsUser();
        Assert.Equal("Quick", saved.NamingSettings.TrimTemplate);
        Assert.Null(saved.UserSettings.Saving.OutputExtension);
    }

    [UiFact]
    public void SaveAsUsesThePickedNameAndFolderOnceAndQuickSaveNumbersTheNextCopy()
    {
        using var settings = new TestSettingsFolder();
        using var destination = new TestSettingsFolder();
        using var clip = new TestClipFixture(twoAudioTracks: false);
        File.WriteAllText(settings.FilePath, """
            {"NamingSettings":{"TrimTemplate":"Quick","Suffix":"Underscore"}}
            """);
        var file = new SettingsFile(settings.Path);
        var profile = new AdvancedSavePreferences(file.LoadAsUser(), file).Settings;
        var source = Path.GetDirectoryName(clip.ClipPath)!;
        var picked = Path.Combine(destination.Path, "Once.mkv");
        using var app = clip.OpenInAppWithSettings(settings.Path);
        var advanced = app.OpenAdvancedSave();
        advanced.SelectTab("Output");
        advanced.SelectVideoValue("FileTypes", "MKV");
        app.OpenPicker(PickerButton.SaveClip).SaveAs(picked);
        WaitForSave(app, picked);
        Assert.Equal(picked, Assert.Single(Directory.GetFiles(destination.Path)));

        SaveAndWait(app, Path.Combine(source, "Quick.mp4"));
        SaveAndWait(app, Path.Combine(source, "Quick_1.mp4"));
        Assert.Equal(profile, new AdvancedSavePreferences(file.LoadAsUser(), file).Settings);
    }

    [UiFact]
    public void InvalidDestinationNeedsAnExplicitRepair()
    {
        using var settings = new TestSettingsFolder();
        using var clip = new TestClipFixture(twoAudioTracks: false);
        File.WriteAllText(settings.FilePath, """{"UserSettings":{"Saving":{"OutputFolder":"clips"}}}""");
        using var app = clip.OpenInAppWithSettings(settings.Path);
        var page = app.OpenSettings();
        page.Select("SavingTab");
        page.Capture("invalid-settings");
        var draft = app.OpenAdvancedSave();
        draft.SelectTab("Output");
        draft.Capture("invalid-output");
        Assert.False(draft.HasControl("SaveDefault"));
        Assert.False(draft.HasControl("SaveOnce"));
        draft.SelectTab("Preview");
        Assert.Contains("folder is invalid", draft.WaitForText("PreviewStatus"));
        draft.Capture("invalid-preview");
        draft.SelectTab("Output");
        draft.SelectFolder("Source folder");
        Assert.True(draft.HasControl("SaveDefault"));
        Assert.True(draft.HasControl("SaveOnce"));
        draft.SaveAsDefault();
        draft.SelectTab("Preview");
        Assert.Equal($"Trimmed {clip.FileName}", draft.WaitForText("TrimName"));
        Assert.Equal(SaveFolder.Source, new SettingsFile(settings.Path).LoadAsUser().UserSettings.Saving.OutputFolder);
        draft.Capture("repaired-preview");
    }

    [UiFact]
    public void OutputFolderSurvivesRestartAndCanReturnToTheSource()
    {
        using var settings = new TestSettingsFolder();
        using var folder = new TestSettingsFolder();
        using var clip = new TestClipFixture(twoAudioTracks: false);
        File.WriteAllText(settings.FilePath, """{"UserSettings":{"Saving":{"SaveHistoryEnabled":true}},"VideoSettings":{"Reencode":false}}""");
        var name = Path.ChangeExtension($"Trimmed {clip.FileName}", ".mkv");
        using (var app = clip.OpenInAppWithSettings(settings.Path))
        {
            var output = app.OpenAdvancedSave();
            output.SelectTab("Output");
            output.SelectVideoValue("FileTypes", "MKV");
            app.OpenOutputFolderPicker(output).SelectFolder(folder.Path);
            output.WaitForRecentFolder(folder.Path);
            output.SaveAsDefault();
            var page = app.OpenSettings();
            page.Select("SavingTab");
            Assert.Equal(folder.Path, page.Find("QuickSaveFolder").Name);
            Assert.Empty(Directory.GetFiles(folder.Path));
            Assert.True(app.CloseMainWindow());
        }

        using var restarted = clip.OpenInAppWithSettings(settings.Path);
        var custom = Path.Combine(folder.Path, name);
        SaveAndWait(restarted, custom);
        var entry = Assert.Single(SavedOutput.Read(settings.Path));
        Assert.Equal(clip.ClipPath, entry.Source);
        Assert.Equal(custom, entry.Output);
        Assert.Equal(custom, Assert.Single(Directory.GetFiles(folder.Path)));

        var advanced = restarted.OpenAdvancedSave();
        advanced.SelectTab("Output");
        advanced.SelectFolder("Source folder");
        advanced.SaveAsDefault();
        advanced.Close();
        var saved = new SettingsFile(settings.Path).LoadAsUser().UserSettings.Saving;
        Assert.Equal(SaveFolder.Source, saved.OutputFolder);
        Assert.Equal(Path.GetExtension(name), saved.OutputExtension?.Suffix);
        var source = Path.GetDirectoryName(clip.ClipPath) ?? throw new InvalidOperationException("Missing source folder.");
        var besideSource = Path.Combine(source, name);
        SaveAndWait(restarted, besideSource);
        Assert.Equal([entry, entry with { Output = besideSource }], SavedOutput.Read(settings.Path));
        Assert.False(File.Exists(SavedOutput.HistoryPath(source)));
        Assert.Equal(custom, Assert.Single(Directory.GetFiles(folder.Path)));
    }

    [UiFact]
    public void CompressedOnlySkipsAnIncompatibleTrimAndPreservesAnEarlierCopy()
    {
        using var settings = new TestSettingsFolder();
        using var clip = new TestClipFixture(twoAudioTracks: true);
        File.WriteAllText(settings.FilePath, """
            {
              "VideoSettings": { "Reencode": true, "Encoder": "libx264", "Preset": "ultrafast", "Height": 480 },
              "UserSettings": { "Saving": { "OutputExtension": ".webm", "SaveHistoryEnabled": true } },
              "NamingSettings": { "ShareTemplate": "<FILENAME>.share", "Suffix": "Underscore" },
              "ShareSettings": { "SeparateFile": false, "UseTrimmedFile": true }
            }
            """);
        var earlier = clip.CopyClipAs(Path.ChangeExtension(clip.FileName, ".share.mp4"));
        var next = Path.ChangeExtension(earlier, null) + "_1.mp4";
        using var app = clip.OpenInAppWithSettings(settings.Path);
        app.Page.MarkRange(StartMs, EndMs);

        SaveAndWait(app, next);

        Assert.Equal(File.ReadAllBytes(clip.ClipPath), File.ReadAllBytes(earlier));
        var folder = Path.GetDirectoryName(clip.ClipPath) ?? throw new InvalidOperationException("Missing source folder.");
        var entry = Assert.Single(SavedOutput.Read(settings.Path));
        Assert.Equal("share", entry.Kind);
        Assert.Equal(next, entry.Output);
        Assert.Equal(next, Assert.Single(Directory.GetFiles(folder).Except([clip.ClipPath, earlier])));
        using var media = Probe(next);
        var streams = media.RootElement.GetProperty("streams").EnumerateArray();
        var video = Assert.Single(streams, stream => stream.GetProperty("codec_type").GetString() == "video");
        Assert.Equal(480, video.GetProperty("height").GetInt32());
        AssertMarkedDuration(video, MainWindowPage.FrameToleranceMs);
        AssertAudioTones(next, includeFirstTrack: true);
    }

    [UiFact]
    public void PreviewShowsTheNamesThatSaveUsesAfterRestartWithoutWritingFiles()
    {
        using var settings = new TestSettingsFolder();
        using var clip = new TestClipFixture(twoAudioTracks: true);
        File.WriteAllText(settings.FilePath, """
            {"UserSettings":{"Saving":{"SaveHistoryEnabled":true}},"VideoSettings":{"Reencode":true,"Encoder":"libx264","Preset":"ultrafast"}}
            """);
        var existing = clip.CopyClipAs("game.mp4");
        var directory = Path.GetDirectoryName(clip.ClipPath)!;
        using (var app = clip.OpenInAppWithSettings(settings.Path))
        {
            var page = app.OpenSettings();
            page.Select("SavingTab");
            page.ShowNames();
            page.Choose("DuplicateSuffixBox", "name_1");
            const string template = "game";
            page.SetTemplate("TrimTemplate", template);
            page.SetTemplate("ShareTemplate", template);
            page.Invoke("SaveNames");
            Retry.WhileFalse(() => !page.Find("SaveNames").IsEnabled, UiTiming.Timeout, UiTiming.PollInterval, throwOnTimeout: true);
            Assert.True(app.CloseMainWindow());
        }

        using var restarted = clip.OpenInAppWithSettings(settings.Path);
        restarted.Page.MarkRange(StartMs, EndMs);
        var preview = restarted.OpenAdvancedSave();
        preview.SelectTab("Preview");
        var trim = preview.WaitForText("TrimName");
        var share = preview.WaitForText("ShareName");
        Assert.Equal("game_1.mp4", trim);
        Assert.Equal("game_2.mp4", share);
        Assert.Contains("libx264", preview.WaitForText("ShareOptions"));
        preview.ShowCommands();
        Assert.Contains(clip.FileName, preview.WaitForText("Commands"));
        Assert.Empty(Directory.GetFiles(directory).Except([clip.ClipPath, existing]));
        Assert.False(File.Exists(SavedOutput.HistoryPath(settings.Path)));
        preview.Close();

        SaveAndWait(restarted, Path.Combine(directory, share));
        Assert.True(File.Exists(Path.Combine(directory, trim)));
        Assert.Equal(
            [Path.Combine(directory, trim), Path.Combine(directory, share)],
            SavedOutput.Read(settings.Path).Select(item => item.Output)
        );
        Assert.False(File.Exists(SavedOutput.HistoryPath(directory)));
        Assert.Equal(File.ReadAllBytes(clip.ClipPath), File.ReadAllBytes(existing));
    }

    [UiFact]
    public void EncodingShowsProgressBelowTheControlsWithoutMovingTheTimeline()
    {
        using var settings = new TestSettingsFolder();
        using var clip = new TestClipFixture();
        // Give UI Automation time to observe the running encode on a fast CPU.
        File.WriteAllText(settings.FilePath, """
            {
                "ShareSettings": { "SeparateFile": false },
                "NamingSettings": { "ShareTemplate": "share" },
                "VideoSettings": { "Reencode": true, "Encoder": "libx264", "Preset": "slow", "Height": 1080 }
            }
            """);
        using var app = clip.OpenInAppWithSettings(settings.Path);
        var page = app.Page;
        var timeline = page.SeekSlider.BoundingRectangle;
        var selection = page.SelectionLabel.Name;
        var output = Path.Combine(Path.GetDirectoryName(clip.ClipPath)!, "share.mp4");

        page.SaveButton.Patterns.Invoke.Pattern.Invoke();
        var progress = Retry.WhileNull(
            () => app.Window.FindFirstDescendant(factory => factory.ByAutomationId("ExportBar")),
            UiTiming.Timeout, UiTiming.PollInterval, throwOnTimeout: true
        ).Result;
        Assert.NotNull(progress);
        Assert.True(progress.BoundingRectangle.Top >= page.SaveButton.BoundingRectangle.Bottom);
        Assert.Equal(timeline, page.SeekSlider.BoundingRectangle);
        Assert.Equal(selection, page.SelectionLabel.Name);

        WaitForSave(app, output);
        Assert.Equal(timeline, page.SeekSlider.BoundingRectangle);
        Assert.Equal(selection, page.SelectionLabel.Name);
        Assert.Null(app.Window.FindFirstDescendant(factory => factory.ByAutomationId("ExportBar")));
    }

    [UiFact]
    public void BrowseCancellationKeepsTheDraftAndRecentFoldersStaySeparateFromQuickSave()
    {
        using var settings = new TestSettingsFolder();
        using var folder = new TestSettingsFolder();
        using var clip = new TestClipFixture(twoAudioTracks: false);
        using var app = clip.OpenInAppWithSettings(settings.Path);
        var output = app.OpenAdvancedSave();
        output.SelectTab("Output");
        output.SelectFolder("Source folder / Clips");
        app.OpenOutputFolderPicker(output).Cancel();
        output.SelectTab("Preview");
        var source = Path.GetDirectoryName(clip.ClipPath)!;
        var clips = Path.Combine(source, "Clips");
        Assert.Equal(clips, output.WaitForText("PreviewFolder"));
        Assert.False(Directory.Exists(clips));
        output.SelectTab("Output");
        app.OpenOutputFolderPicker(output).SelectFolder(folder.Path);
        output.WaitForRecentFolder(folder.Path);
        output.Save();
        var name = $"Trimmed {clip.FileName}";
        WaitForSave(app, Path.Combine(folder.Path, name));

        var next = app.OpenAdvancedSave();
        next.SelectTab("Output");
        next.SelectFolder($"Recent · {folder.Path}");
        next.SelectTab("Preview");
        Assert.Equal(folder.Path, next.WaitForText("PreviewFolder"));
        next.Cancel();
        SaveAndWait(app, Path.Combine(source, name));
        Assert.False(File.Exists(SavedOutput.HistoryPath(settings.Path)));
    }

    private static void SaveAndWait(ClipChopperApp app, string output)
    {
        app.Page.SaveButton.Patterns.Invoke.Pattern.Invoke();
        WaitForSave(app, output);
    }

    private static void WaitForSave(ClipChopperApp app, string output)
    {
        Retry.WhileFalse(
            () => File.Exists(output) && new FileInfo(output).Length > 0 && app.Page.SaveButton.IsEnabled,
            TimeSpan.FromSeconds(30),
            UiTiming.PollInterval,
            throwOnTimeout: true
        );
    }
}
