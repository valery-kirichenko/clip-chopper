using System.Diagnostics;
using System.Drawing;
using ClipChopper.Configuration;
using ClipChopper.WinUIApp.CommandLine;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using ClipChopper.WinUIApp.UiTests.Platform;
using ClipChopper.WinUIApp.UiTests.Tests.Cases;
using FlaUI.Core.Definitions;
using FlaUI.Core.Tools;
using Xunit;
using Screen = System.Windows.Forms.Screen;

namespace ClipChopper.WinUIApp.UiTests.Tests.Settings;

[Collection("UI")]
public sealed class SettingsWindowTests
{
    private readonly TestClipFixture _clip;

    public SettingsWindowTests(TestClipFixture clip)
    {
        _clip = clip;
    }

    [UiFact(hiddenOnly: true)]
    public void SettingsOpensAfterWindowSwitch()
    {
        using var folder = new TestSettingsFolder();
        using var app = _clip.OpenInAppWithSettings(folder.Path, openClip: false);
        app.NotifyActivation(true);
        app.Page.MoreButton.Patterns.Invoke.Pattern.Invoke();
        app.WaitForMoreItem("SettingsButton");
        Assert.Null(app.FindMoreItem("MicaKind"));
        Assert.Null(app.FindMoreItem("PreciseSeeking"));
        app.NotifyActivation(false);
        WaitFor(() => app.FindMoreItem("SettingsButton") == null);
        app.NotifyActivation(true);
        var page = app.OpenSettings();
        Assert.True(page.IsVisible("ResetPreferences"));
        page.Select("AppearanceTab");
        Assert.True(page.Find("UseMicaAlt").Properties.IsKeyboardFocusable.Value);
    }

    [UiFact]
    public void UpdateNoticeReopensOnlyAbout()
    {
        using var folder = new TestSettingsFolder();
        File.WriteAllText(Path.Combine(folder.Path, "test-release.json"),
            """{"tag_name":"v99.0.0","draft":false,"prerelease":false}""");
        using var app = _clip.OpenInAppWithSettings(folder.Path, openClip: false);
        var page = app.OpenSettings();
        page.Select("AboutTab");
        page.Invoke("CheckUpdates");
        WaitFor(() => page.IsVisible("ViewRelease"));
        Assert.True(DesktopWindows.Close(page.Handle));
        WaitFor(() => !OwnedDialogFinder.IsOpen(page.Handle));

        var opened = app.OpenUpdateNotice();
        WaitFor(() => opened.IsVisible("ViewRelease"));
        Assert.False(opened.IsVisible("ResetPreferences"));
        Assert.True(opened.Find("AboutTab").Patterns.SelectionItem.Pattern.IsSelected.Value);
        Assert.Contains("99.0.0", opened.Find("UpdateStatusText").Name);

        bool NoticeVisible() => app.Window.FindFirstDescendant(f => f.ByAutomationId("UpdateNotice")) is { IsOffscreen: false };
        Assert.True(NoticeVisible());
        Assert.True(opened.IsVisible("DismissUpdate"));
        opened.Invoke("DismissUpdate");
        WaitFor(() => !NoticeVisible() && !opened.IsVisible("ViewRelease"));
        Assert.False(opened.IsVisible("DismissUpdate"));
        Assert.False(opened.IsVisible("UpdateStatusText"));
        Assert.True(opened.Find("CheckUpdates").IsEnabled);

        opened.Invoke("CheckUpdates");
        WaitFor(() => NoticeVisible() && opened.IsVisible("ViewRelease"));
        Assert.Contains("99.0.0", opened.Find("UpdateStatusText").Name);
    }

    [UiFact]
    public void DailyUpdateChecksAreOptionalAndResetToManual()
    {
        using var folder = new TestSettingsFolder();
        var file = new SettingsFile(folder.Path);
        using var app = _clip.OpenInAppWithSettings(folder.Path, openClip: false);
        var page = app.OpenSettings();
        page.Select("AboutTab");
        WaitFor(() => page.IsVisible("CheckUpdates"));
        var daily = page.Find("DailyUpdates").Patterns.Toggle.Pattern;
        Assert.Equal(ToggleState.Off, daily.ToggleState.Value);
        Assert.True(page.Find("CheckUpdates").IsEnabled);
        page.Capture("about-updates");
        Assert.Equal("Stable", page.Selection("ChannelChoice"));
        page.Choose("ChannelChoice", "Pre-release");
        WaitFor(() => file.LoadAsUser().UserSettings.Updates.Channel == ReleaseChannel.PreRelease);
        File.WriteAllText(Path.Combine(folder.Path, "test-release.json"),
            """[{"tag_name":"v99.0.0-rc.2","draft":false,"prerelease":true}]""");
        page.Invoke("CheckUpdates");
        WaitFor(() => page.IsVisible("ViewRelease"));
        Assert.Contains("99.0.0-rc.2", page.Find("UpdateStatusText").Name);
        page.Capture("about-preview-release");
        daily.Toggle();
        WaitFor(() => file.LoadAsUser().UserSettings.Updates.CheckDaily);
        page.Resize(360, 520);
        Assert.True(page.Bounds.Contains(page.Find("DailyUpdates").BoundingRectangle));
        page.Capture("about-updates-narrow");
        page.Select("GeneralTab");
        page.Invoke("ResetPreferences");
        page.Invoke("ConfirmReset");
        WaitFor(() => !file.LoadAsUser().UserSettings.Updates.CheckDaily);
        page.Select("AboutTab");
        Assert.Equal(ToggleState.Off, page.Find("DailyUpdates").Patterns.Toggle.Pattern.ToggleState.Value);
        Assert.Equal("Stable", page.Selection("ChannelChoice"));
        Assert.False(page.IsVisible("ViewRelease"));
        Assert.True(page.Find("CheckUpdates").IsEnabled);
    }

    [UiTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReusesSettingsOnTheEditorDisplayAndClosesItWithTheEditor(bool resize)
    {
        using var folder = new TestSettingsFolder();
        using var app = _clip.OpenInAppWithSettings(folder.Path, openClip: false);
        Assert.True(app.Page.OpenFolderButton.IsEnabled);
        var page = app.OpenSettings();
        Assert.True(WindowStyleReader.HasNoActivateStyle(page.Handle));
        var original = Screen.FromRectangle(app.Window.BoundingRectangle);
        AssertCentered(page, original.WorkingArea, app.WindowDpi);
        if (resize)
        {
            RunSafety.Record("Resizing Settings to 420 by 460.");
            page.Resize(420, 460);
        }
        var manual = page.Bounds;
        RunSafety.Record($"Minimizing Settings at {manual.Width} by {manual.Height} pixels.");
        DesktopWindows.Minimize(page.Handle);
        WaitFor(() => WindowStyleReader.IsMinimized(page.Handle));
        RunSafety.Record("Settings minimized. Reopening from the editor.");
        Assert.Equal(page.Handle, app.OpenSettings().Handle);
        WaitFor(() => !WindowStyleReader.IsMinimized(page.Handle) && page.Bounds == manual);
        WaitFor(() => page.IsVisible("ResetPreferences"));
        RunSafety.Record("Settings restored at the previous bounds.");

        foreach (var screen in Screen.AllScreens.Where(screen => !screen.Equals(original)))
        {
            var area = screen.WorkingArea;
            app.Window.Patterns.Transform.Pattern.Move(area.Left, area.Top);
            Assert.Equal(screen, Screen.FromRectangle(app.Window.BoundingRectangle));
            Assert.Equal(page.Handle, app.OpenSettings().Handle);
            AssertCentered(page, area, app.WindowDpi);
        }

        Assert.True(app.CloseMainWindow());
    }

    [UiTheory]
    [ClassData(typeof(ThemeCases))]
    public void KeepsAboutAccessibleAcrossLayouts(LaunchTheme theme)
    {
        using var folder = new TestSettingsFolder();
        var options = new AppLaunchOptions { Theme = theme };
        using var app = _clip.OpenInAppWithSettings(folder.Path, openClip: false, options);
        var page = app.OpenSettings();
        WaitFor(() => page.IsVisible("ResetPreferences"));
        Assert.True(page.Find("ResetPreferences").Properties.IsKeyboardFocusable.Value);
        page.Capture($"settings-general-{theme}");
        page.Select("PlaybackTab");
        WaitFor(() => page.IsVisible("StartupVolume"));
        Assert.True(page.Find("PreciseSeeking").Properties.IsKeyboardFocusable.Value);
        page.Capture($"settings-playback-{theme}");
        page.Select("AppearanceTab");
        WaitFor(() => page.IsVisible("ThemeChoice"));
        page.Capture($"settings-appearance-{theme}");
        page.Select("GeneralTab");
        page.Invoke("ResetPreferences");
        WaitFor(() => page.IsVisible("CancelReset"));
        Assert.True(page.Find("CancelReset").Properties.IsKeyboardFocusable.Value);
        page.Capture($"settings-confirm-{theme}");
        AssertCaptionContrast(page, theme);
        page.Select("AboutTab");
        var version = FileVersionInfo.GetVersionInfo(TestPaths.AppExePath).ProductVersion;
        Assert.NotNull(version);
        Assert.Equal(AppConstants.DisplayName, page.Find("Product").Name);
        Assert.Equal($"Version {version.Split('+')[0]}", page.Find("ProductVersion").Name);
        page.Capture($"settings-about-{theme}");

        page.Resize(360, 520);
        WaitFor(() => page.IsVisible("ProductVersion") && page.IsVisible("AboutTab") && page.IsVisible("GeneralTab"));
        var narrow = page.Bounds;
        Assert.True(narrow.Contains(page.Find("ProductVersion").BoundingRectangle));
        Assert.True(narrow.Contains(page.Find("Authors").BoundingRectangle));
        page.Capture($"settings-about-narrow-{theme}");
        DesktopWindows.Maximize(page.Handle);
        WaitFor(() => DesktopWindows.IsMaximized(page.Handle) && page.IsVisible("ProductVersion"));
        page.Capture($"settings-about-maximized-{theme}");
        DesktopWindows.Restore(page.Handle);
        WaitFor(() => page.Bounds == narrow && page.IsVisible("ProductVersion"));
        page.Capture($"settings-about-restored-{theme}");
        page.Select("PlaybackTab");
        WaitFor(() => page.IsVisible("StartupVolume"));
        Assert.True(page.Bounds.Contains(page.Find("VolumeLevel").BoundingRectangle));
        Assert.True(page.Bounds.Contains(page.Find("PreciseSeeking").BoundingRectangle));
        page.Capture($"settings-playback-narrow-{theme}");
        page.Select("AppearanceTab");
        WaitFor(() => page.IsVisible("UseMicaAlt"));
        Assert.True(page.Bounds.Contains(page.Find("ThemeChoice").BoundingRectangle));
        Assert.True(page.Bounds.Contains(page.Find("UseMicaAlt").BoundingRectangle));
        page.Capture($"settings-appearance-narrow-{theme}");
        page.Select("GeneralTab");
        WaitFor(() => page.IsVisible("ResetPreferences"));
        Assert.False(page.IsVisible("ConfirmReset"));
        page.Invoke("ResetPreferences");
        WaitFor(() => page.IsVisible("ConfirmReset"));
        Assert.True(page.Bounds.Contains(page.Find("ResetDetails").BoundingRectangle));
        Assert.True(page.Bounds.Contains(page.Find("ConfirmReset").BoundingRectangle));
        page.Capture($"settings-confirm-narrow-{theme}");
    }

    [UiFact]
    public void AppearanceChangesLiveSurvivesRestartAndRespectsLaunchTheme()
    {
        using var folder = new TestSettingsFolder();
        using (var app = _clip.OpenInAppWithSettings(folder.Path, openClip: false))
        {
            var page = app.OpenSettings();
            page.Select("AppearanceTab");
            Assert.Equal("System", page.Selection("ThemeChoice"));
            page.Choose("ThemeChoice", "Light");
            WaitForTitle(app, LaunchTheme.Light);
            page.Choose("ThemeChoice", "Dark");
            WaitForTitle(app, LaunchTheme.Dark);
            page.Find("UseMicaAlt").Patterns.Toggle.Pattern.Toggle();
            Assert.True(app.CloseMainWindow());
        }

        var options = new AppLaunchOptions { Theme = LaunchTheme.Light };
        using (var app = _clip.OpenInAppWithSettings(folder.Path, openClip: false, options))
        {
            WaitForTitle(app, LaunchTheme.Light);
            Assert.True(app.CloseMainWindow());
        }

        using var restarted = _clip.OpenInAppWithSettings(folder.Path, openClip: false);
        WaitForTitle(restarted, LaunchTheme.Dark);
        var settings = restarted.OpenSettings();
        settings.Select("AppearanceTab");
        Assert.Equal("Dark", settings.Selection("ThemeChoice"));
        Assert.Equal(ToggleState.On, settings.Find("UseMicaAlt").Patterns.Toggle.Pattern.ToggleState.Value);
        settings.Select("GeneralTab");
        settings.Invoke("ResetPreferences");
        settings.Invoke("ConfirmReset");
        settings.Select("AppearanceTab");
        Assert.Equal("System", settings.Selection("ThemeChoice"));
        Assert.Equal(ToggleState.Off, settings.Find("UseMicaAlt").Patterns.Toggle.Pattern.ToggleState.Value);
    }

    private static void AssertCaptionContrast(SettingsPage page, LaunchTheme theme)
    {
        // Sample only the caption buttons. A theme mismatch can leave white icons on a light title bar.
        using var image = WindowCapture.Print(page.Handle, page.Bounds.Size);
        var dpi = WindowDpiReader.Read(page.Handle);
        int Scale(int value) => CaptureRegions.Scale(value, dpi);
        var buttons = Rectangle.FromLTRB(image.Width - Scale(138), Scale(8), image.Width - Scale(14), Scale(25));
        var contrast = CaptureLuminance.Measure(image, buttons).Deviation;
        // The unreadable light caption measured 1.94. The dimmest readable caption measured 15.88.
        Assert.True(contrast > 5, $"Caption buttons blend into the {theme} title bar (deviation {contrast:F1}).");
    }

    private static void WaitForTitle(ClipChopperApp app, LaunchTheme theme)
    {
        var region = CaptureRegions.TitleBar(app.Window.BoundingRectangle, app.WindowDpi);
        WaitFor(() =>
        {
            using var image = WindowCapture.Print(app.Window.Properties.NativeWindowHandle.Value, app.Window.BoundingRectangle.Size);
            var brightness = CaptureLuminance.Measure(image, region).Mean;
            return theme == LaunchTheme.Dark ? brightness < 60 : brightness > 200;
        });
    }

    [UiFact]
    public void PlaybackAndPaneChoicesSurviveRestartAndReset()
    {
        using var folder = new TestSettingsFolder();
        const int wide = 320;
        const int volume = 37;
        using (var app = _clip.OpenInAppWithSettings(folder.Path, openClip: false))
        {
            var before = app.Page.DirectoryList.BoundingRectangle.Width;
            var page = app.OpenSettings();
            var preview = page.Find("PlayerPreview").BoundingRectangle.Left;
            page.Choose("PaneWidth", $"{wide} px");
            WaitFor(() => page.Find("PlayerPreview").BoundingRectangle.Left > preview);
            Assert.Equal(before, app.Page.DirectoryList.BoundingRectangle.Width);
            page.Select("PlaybackTab");
            page.Choose("PreciseSeeking", "Always");
            page.Find("StartupVolume").Patterns.RangeValue.Pattern.SetValue(volume);
            WaitFor(() => page.Find("VolumeLevel").Name == $"{volume}%");
            Assert.True(app.CloseMainWindow());
        }

        using (var app = _clip.OpenInAppWithSettings(folder.Path, openClip: false))
        {
            var expected = CaptureRegions.Scale(wide, app.WindowDpi);
            Assert.InRange(app.Page.DirectoryList.BoundingRectangle.Width, expected - 1, expected + 1);
            var original = app.Window.BoundingRectangle;
            var narrow = CaptureRegions.Scale(480, app.WindowDpi);
            app.Window.Patterns.Transform.Pattern.Resize(narrow, original.Height);
            WaitFor(() => app.Page.DirectoryList.BoundingRectangle.Width <= narrow / 2);
            Assert.True(app.Window.BoundingRectangle.Contains(app.Page.PlayButton.BoundingRectangle));
            app.Window.Patterns.Transform.Pattern.Resize(original.Width, original.Height);
            WaitFor(() => Math.Abs(app.Page.DirectoryList.BoundingRectangle.Width - expected) <= 1);
            var page = app.OpenSettings();
            Assert.Equal($"{wide} px", page.Selection("PaneWidth"));
            page.Select("PlaybackTab");
            Assert.Equal("Always", page.Selection("PreciseSeeking"));
            Assert.Equal(volume, page.Find("StartupVolume").Patterns.RangeValue.Pattern.Value.Value);
            page.Select("GeneralTab");
            page.Invoke("ResetPreferences");
            page.Invoke("ConfirmReset");
            WaitFor(() => page.Selection("PaneWidth") == "256 px");
            page.Select("PlaybackTab");
            Assert.Equal("Auto", page.Selection("PreciseSeeking"));
            Assert.Equal(100, page.Find("StartupVolume").Patterns.RangeValue.Pattern.Value.Value);
            Assert.True(app.CloseMainWindow());
        }

        using var restarted = _clip.OpenInAppWithSettings(folder.Path, openClip: false);
        var defaults = CaptureRegions.Scale(256, restarted.WindowDpi);
        Assert.InRange(restarted.Page.DirectoryList.BoundingRectangle.Width, defaults - 1, defaults + 1);
        var playback = restarted.OpenSettings();
        playback.Select("PlaybackTab");
        Assert.Equal("Auto", playback.Selection("PreciseSeeking"));
        Assert.Equal(100, playback.Find("StartupVolume").Patterns.RangeValue.Pattern.Value.Value);
    }

    [UiFact]
    public void SavingShowsTheSavedProfileAndPreservesAnUnfinishedName()
    {
        using var folder = new TestSettingsFolder();
        using var app = _clip.OpenInAppWithSettings(folder.Path, openClip: false);
        var page = app.OpenSettings();
        page.Select("SavingTab");
        WaitFor(() => page.IsVisible("OpenAdvancedSave"));
        var original = page.Find("QuickSaveProfile").Name;
        Assert.Contains("source type", original);
        Assert.Equal(ToggleState.Off, page.Find("SaveHistory").Patterns.Toggle.Pattern.ToggleState.Value);
        page.Capture("settings-saving");
        page.Resize(360, 520);
        WaitFor(() => page.IsVisible("AboutTab") && page.IsVisible("SavingTab"));
        Assert.True(page.Bounds.Contains(page.Find("OpenAdvancedSave").BoundingRectangle));
        page.Capture("settings-saving-narrow");
        page.ShowNames();
        page.Capture("settings-names-narrow");
        page.Resize(EditorDefaults.SettingsWidth, EditorDefaults.SettingsHeight);
        page.ShowNames();
        page.SetTemplate("TrimTemplate", "Cut <FILENAME>");
        Assert.Equal("Cut clip.mp4", page.Find("TrimExample").Name);
        page.Select("GeneralTab");
        page.Select("SavingTab");
        var advanced = app.OpenAdvancedSave(page);
        const string encoder = "H.264 (CPU)";
        const string bitrate = "2500";
        advanced.SelectOption("Re-encode (slower)...");
        advanced.SelectVideoValue("Encoder", encoder);
        advanced.SelectVideoValue("Bitrate", bitrate);
        advanced.SelectTab("Output");
        advanced.SelectVideoValue("FileTypes", "MKV");
        advanced.SelectVideoValue("ShareType", "MOV");
        Assert.Equal(original, page.Find("QuickSaveProfile").Name);
        advanced.SaveAsDefault();
        advanced.Close();
        WaitFor(() => page.Find("QuickSaveProfile").Name.Contains("MKV"));
        var profile = page.Find("QuickSaveProfile").Name;
        Assert.Contains("Compressed MOV", profile);
        Assert.Contains(encoder, profile);
        Assert.Contains($"{bitrate} kbps", profile);
        Assert.Contains("mix all tracks", profile);
        page.Capture("settings-saving-profile");
        page.ShowNames();
        Assert.Equal("Cut clip.mkv", page.Find("TrimExample").Name);
        Assert.EndsWith(".mov", page.Find("ShareExample").Name);
        Assert.True(page.Find("SaveNames").IsEnabled);
        page.Capture("settings-names");
        page.SetTemplate("ShareTemplate", "<invalid>");
        WaitFor(() => !page.Find("SaveNames").IsEnabled);
        page.ShowNames();
        Assert.Contains("Compressed", page.Find("NamingError").Name);
        page.Capture("settings-names-invalid");
    }

    [UiFact]
    public void SavingRollsBackHistoryAndLetsTheUserRetryNamesAfterAWriteFailure()
    {
        using var folder = new TestSettingsFolder();
        var file = new SettingsFile(folder.Path);
        Assert.True(file.TrySavePreviousPath(folder.Path));
        var before = file.LoadAsUser();
        const string template = "Cut <FILENAME>";
        using (var app = _clip.OpenInAppWithSettings(folder.Path, openClip: false))
        {
            var page = app.OpenSettings();
            page.Select("SavingTab");
            var toggle = page.Find("SaveHistory").Patterns.Toggle.Pattern;
            using (File.OpenRead(folder.FilePath))
            {
                toggle.Toggle();
                WaitFor(() => page.IsVisible("HistoryError"));
                Assert.Equal(ToggleState.Off, toggle.ToggleState.Value);
                page.Capture("settings-history-error");
                page.ShowNames();
                page.SetTemplate("TrimTemplate", template);
                page.Invoke("SaveNames");
                WaitFor(() => page.Find("NamingError").Name.Contains(SettingsFile.FileName));
                page.ShowNames();
                page.Capture("settings-names-error");
            }

            Assert.Equal(before.NamingSettings, file.LoadAsUser().NamingSettings);
            Assert.False(file.LoadAsUser().UserSettings.Saving.SaveHistoryEnabled);
            page.Invoke("SaveNames");
            WaitFor(() => !page.Find("SaveNames").IsEnabled);
            page.Select("GeneralTab");
            page.Select("SavingTab");
            page.Find("SaveHistory").Patterns.Toggle.Pattern.Toggle();
            WaitFor(() => file.LoadAsUser().UserSettings.Saving.SaveHistoryEnabled);
            Assert.False(page.IsVisible("HistoryError"));
            page.Capture("settings-history-on");
            Assert.True(app.CloseMainWindow());
        }

        using var restarted = _clip.OpenInAppWithSettings(folder.Path, openClip: false);
        var restored = restarted.OpenSettings();
        restored.Select("SavingTab");
        Assert.Equal(ToggleState.On, restored.Find("SaveHistory").Patterns.Toggle.Pattern.ToggleState.Value);
        Assert.Equal(template, restored.Find("TrimTemplate").Patterns.Value.Pattern.Value.Value);
        restored.Select("GeneralTab");
        restored.Invoke("ResetPreferences");
        restored.Invoke("ConfirmReset");
        WaitFor(() => restored.Find("ResetStatus").Name == "Settings restored.");
        restored.Select("SavingTab");
        Assert.Equal(ToggleState.Off, restored.Find("SaveHistory").Patterns.Toggle.Pattern.ToggleState.Value);
        Assert.Equal(before.NamingSettings.TrimTemplate, restored.Find("TrimTemplate").Patterns.Value.Pattern.Value.Value);
    }

    [UiFact]
    public void ResetRestoresFileOrderWithoutRemovingVideosOrHistory()
    {
        using var folder = new TestSettingsFolder();
        var file = new SettingsFile(folder.Path);
        const string first = "a.mp4";
        const string second = "b.mp4";
        var history = SavedOutput.HistoryPath(folder.Path);
        const string earlier = "{\"ClipChopper\":2,\"Output\":\"old.mp4\"}\ninvalid record\n";
        File.WriteAllBytes(Path.Combine(folder.Path, first), [1, 2]);
        File.WriteAllBytes(Path.Combine(folder.Path, second), [3]);
        File.WriteAllText(history, earlier);
        Assert.True(new AdvancedSavePreferences(file.LoadAsUser(), file).TrySetHistoryEnabled(true));
        Assert.True(file.TrySavePreviousPath(folder.Path));
        Assert.True(file.TrySaveSortAttribute(SortAttributeEnum.Size));
        using var app = _clip.OpenInAppWithSettings(folder.Path, openClip: false);
        app.Page.WaitForFileOrder(second, first);
        var page = app.OpenSettings();
        page.Invoke("ResetPreferences");
        page.Invoke("ConfirmReset");
        app.Page.WaitForFileOrder(first, second);
        Assert.False(file.LoadAsUser().UserSettings.Saving.SaveHistoryEnabled);
        Assert.Equal(earlier, File.ReadAllText(history));
        Assert.Equal(new byte[] { 1, 2 }, File.ReadAllBytes(Path.Combine(folder.Path, first)));
        Assert.Equal(new byte[] { 3 }, File.ReadAllBytes(Path.Combine(folder.Path, second)));
    }

    [UiFact]
    public void ResetSortsTheCurrentListAfterTheFolderMoves()
    {
        using var settings = new TestSettingsFolder();
        using var media = new TestSettingsFolder();
        var folder = Directory.CreateDirectory(Path.Combine(media.Path, "original"));
        File.WriteAllBytes(Path.Combine(folder.FullName, "a.mp4"), [1, 2]);
        File.WriteAllBytes(Path.Combine(folder.FullName, "b.mp4"), [3]);
        var file = new SettingsFile(settings.Path);
        Assert.True(file.TrySavePreviousPath(folder.FullName));
        Assert.True(file.TrySaveSortAttribute(SortAttributeEnum.Size));
        using var app = _clip.OpenInAppWithSettings(settings.Path, openClip: false);
        app.Page.WaitForFileOrder("b.mp4", "a.mp4");
        var page = app.OpenSettings();
        folder.MoveTo(Path.Combine(media.Path, "moved"));

        page.Invoke("ResetPreferences");
        page.Invoke("ConfirmReset");

        app.Page.WaitForFileOrder("a.mp4", "b.mp4");
        Assert.Equal("Settings restored.", page.Find("ResetStatus").Name);
    }

    [UiFact]
    public void OnlyConfirmedResetChangesTheOpenProfileAndTheNextLaunch()
    {
        using var folder = new TestSettingsFolder();
        var file = new SettingsFile(folder.Path);
        var defaults = file.LoadAsUser();
        var changed = defaults.VideoSettings with { Reencode = !defaults.VideoSettings.Reencode };
        var preferences = new AdvancedSavePreferences(defaults, file);
        var draft = preferences.CreateDraft();
        draft.SetVideo(changed);
        Assert.True(preferences.TrySaveAsDefault(draft));
        var option = defaults.VideoSettings.Reencode ? "Re-encode (slower)..." : "Keep as is (faster)";
        using (var app = _clip.OpenInAppWithSettings(folder.Path))
        {
            app.Page.MarkRange(TestClipFixture.StartMs, TestClipFixture.EndMs);
            var range = app.Page.ReadRange();
            Assert.NotNull(range);
            var advanced = app.OpenAdvancedSave();
            Assert.False(advanced.IsOptionSelected(option));
            var page = app.OpenSettings();
            var before = File.ReadAllText(folder.FilePath);
            page.Invoke("ResetPreferences");
            page.Invoke("CancelReset");
            WaitFor(() => !page.IsVisible("ConfirmReset"));
            Assert.Equal(before, File.ReadAllText(folder.FilePath));
            Assert.False(advanced.IsOptionSelected(option));

            page.Invoke("ResetPreferences");
            page.Invoke("ConfirmReset");
            WaitFor(() => !OwnedDialogFinder.IsOpen(advanced.Handle));
            Assert.Equal("Settings restored.", page.Find("ResetStatus").Name);
            Assert.Equal(range, app.Page.ReadRange());
            Assert.True(app.OpenAdvancedSave().IsOptionSelected(option));
            Assert.True(app.CloseMainWindow());
        }

        using var restarted = _clip.OpenInAppWithSettings(folder.Path);
        Assert.True(restarted.OpenAdvancedSave().IsOptionSelected(option));
        Assert.Equal(defaults.VideoSettings, file.LoadAsUser().VideoSettings);
    }

    private static void AssertCentered(SettingsPage page, Rectangle area, uint dpi)
    {
        var width = Math.Min(area.Width, CaptureRegions.Scale(EditorDefaults.SettingsWidth, dpi));
        var height = Math.Min(area.Height, CaptureRegions.Scale(EditorDefaults.SettingsHeight, dpi));
        var bounds = new Rectangle(area.Left + (area.Width - width) / 2, area.Top + (area.Height - height) / 2, width, height);
        WaitFor(() => page.Bounds == bounds);
    }

    private static void WaitFor(Func<bool> condition)
    {
        Retry.WhileFalse(condition, UiTiming.Timeout, UiTiming.PollInterval, throwOnTimeout: true, ignoreException: true);
    }
}
