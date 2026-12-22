using System.ComponentModel.DataAnnotations;
using ClipChopper.Configuration;
using ClipChopper.Domain.Media;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests.Settings;

public sealed class SettingsValidationTests
{
    public SettingsValidationTests()
    {
    }

    [Fact]
    public void InvalidEditorOptionsDoNotOverrideMuteOrOtherValidChoices()
    {
        using var folder = new TestSettingsFolder();
        var file = new SettingsFile(folder.Path);
        const string muted = """{"UserSettings":{"Editor":{"FilesPaneWidth":9000,"PreciseSeeking":"Unknown","StartupVolume":0}}}""";
        File.WriteAllText(folder.FilePath, muted);
        var editor = file.LoadAsUser().UserSettings.Editor;
        Assert.Equal(256, editor.FilesPaneWidth);
        Assert.Equal(SeekingMode.Auto, editor.PreciseSeeking);
        Assert.Equal(0, editor.StartupVolume);

        const string invalidVolume = """{"UserSettings":{"Editor":{"FilesPaneWidth":200,"PreciseSeeking":"Always","StartupVolume":101}}}""";
        File.WriteAllText(folder.FilePath, invalidVolume);
        editor = file.LoadAsUser().UserSettings.Editor;
        Assert.Equal(200, editor.FilesPaneWidth);
        Assert.Equal(SeekingMode.Always, editor.PreciseSeeking);
        Assert.Equal(100, editor.StartupVolume);
    }

    [Fact]
    public void HistoryNeedsAnExplicitChoiceAndUsesOnlyTheUserFolder()
    {
        using var user = new TestSettingsFolder();
        var file = new SettingsFile(user.Path);
        Assert.False(file.LoadAsUser().UserSettings.Saving.SaveHistoryEnabled);
        File.WriteAllText(user.FilePath, """
            {
              "UserSettings": {
                "Saving": { "SaveHistoryEnabled": "invalid" },
                "Files": { "SortKind": "Descending" }
              }
            }
            """);
        var preferences = new AdvancedSavePreferences(file.LoadAsUser(), file);
        Assert.Null(preferences.Settings.HistoryDirectory);

        Assert.True(preferences.TrySetHistoryEnabled(true));
        Assert.Equal(user.Path, preferences.Settings.HistoryDirectory);
        var saved = file.LoadAsUser();
        Assert.True(saved.UserSettings.Saving.SaveHistoryEnabled);
        Assert.Equal(SortKindEnum.Descending, saved.UserSettings.Files.Order);
        Assert.Null(new AdvancedSavePreferences(saved, new SettingsFile(null)).Settings.HistoryDirectory);

        var restarted = new AdvancedSavePreferences(saved, file);
        Assert.Equal(user.Path, restarted.Settings.HistoryDirectory);
        Assert.True(restarted.TrySetHistoryEnabled(false));
        Assert.Null(restarted.Settings.HistoryDirectory);
        Assert.False(file.LoadAsUser().UserSettings.Saving.SaveHistoryEnabled);
        Assert.False(File.Exists(SavedOutput.HistoryPath(user.Path)));
    }

    [Fact]
    public void RequiredFieldsAndCustomRulesRunThroughDataAnnotations()
    {
        var media = new SettingsFile(null).LoadAsUser().FFmpegSettings;
        Assert.NotNull(media);
        var required = media with { MachineFolder = string.Empty };
        var errors = new List<ValidationResult>();
        Assert.False(Validator.TryValidateObject(required, new ValidationContext(required), errors, true));
        Assert.Contains(nameof(FFmpegSettings.MachineFolder), Assert.Single(errors).MemberNames);

        var invalid = media with { UserFolder = @"..\bin", DownloadUrl = new Uri("https://name@example.org/") };
        errors.Clear();
        Assert.False(Validator.TryValidateObject(invalid, new ValidationContext(invalid), errors, true));
        var fields = errors.SelectMany(error => error.MemberNames);
        Assert.Contains(nameof(FFmpegSettings.UserFolder), fields);
        Assert.Contains(nameof(FFmpegSettings.DownloadUrl), fields);
    }

    [Theory]
    [InlineData("""{"FFmpegSettings":{"TestedVersion":"bad"}}""")]
    [InlineData("""{"FFmpegSettings":{"DownloadVersion":"bad"}}""")]
    [InlineData("""{"FFmpegSettings":{"ExistingFolder":"relative"}}""")]
    [InlineData("""{"FFmpegSettings":{"ExistingFolder":"C:relative"}}""")]
    [InlineData("""{"FFmpegSettings":{"TestedVersion":null}}""")]
    [InlineData("""{"FFmpegSettings":{"MachineFolder":" "}}""")]
    [InlineData("""{"FFmpegSettings":{"DownloadUrl":"https://name@example.org/"}}""")]
    [InlineData("""{"FFmpegSettings":{"DownloadUrl":"https://["}}""")]
    public void InvalidOverrideRequiresRepairButCannotChangeAdministratorDefaults(string json)
    {
        using var folder = new TestSettingsFolder();
        var file = new SettingsFile(folder.Path);
        var defaults = file.LoadAsUser().FFmpegSettings;
        Assert.NotNull(defaults);
        File.WriteAllText(folder.FilePath, json);
        Assert.Null(file.LoadAsUser().FFmpegSettings);
        Assert.Equal(defaults, file.Load(elevated: true).FFmpegSettings);
        File.Delete(folder.FilePath);
        Assert.Equal(defaults, file.LoadAsUser().FFmpegSettings);
    }

    [Fact]
    public void InvalidAppearanceValuesLeaveTheOtherChoiceIntact()
    {
        using var folder = new TestSettingsFolder();
        var file = new SettingsFile(folder.Path);
        File.WriteAllText(folder.FilePath, """{"UserSettings":{"Appearance":{"Theme":99,"UseMicaAlt":true}}}""");
        var appearance = file.LoadAsUser().UserSettings.Appearance;
        Assert.Equal(AppTheme.System, appearance.Theme);
        Assert.True(appearance.UseMicaAlt);

        File.WriteAllText(folder.FilePath, """{"UserSettings":{"Appearance":{"Theme":"Light","UseMicaAlt":"invalid"}}}""");
        appearance = file.LoadAsUser().UserSettings.Appearance;
        Assert.Equal(AppTheme.Light, appearance.Theme);
        Assert.False(appearance.UseMicaAlt);
    }

    [Fact]
    public void KeepsValidChoicesWhenOtherFieldsAreInvalid()
    {
        using var folder = new TestSettingsFolder();
        const string json = """
            {
              "UserSettings": {
                "Saving": { "OutputExtension": ".MKV", "OutputFolder": "clips", "SaveHistoryEnabled": true },
                "Files": { "PreviousPath": "relative", "SortKind": "Descending", "SortAttribute": "unknown" },
                "Appearance": { "Theme": "Dark", "UseMicaAlt": true },
                "Editor": { "StartupVolume": "loud", "PreciseSeeking": "Always" }
              }
            }
            """;
        File.WriteAllText(folder.FilePath, json);
        var options = new SettingsFile(folder.Path).LoadAsUser();
        Assert.NotNull(options.FFmpegSettings);
        var user = options.UserSettings;
        Assert.Equal(VideoExtension.Mkv, user.Saving.OutputExtension);
        Assert.Null(user.Saving.OutputFolder);
        Assert.True(user.Saving.SaveHistoryEnabled);
        Assert.Null(user.Files.PreviousPath);
        Assert.Equal(SortKindEnum.Descending, user.Files.Order);
        Assert.Equal(SortAttributeEnum.Name, user.Files.SortBy);
        Assert.Equal(AppTheme.Dark, user.Appearance.Theme);
        Assert.True(user.Appearance.UseMicaAlt);
        Assert.Equal(100, user.Editor.StartupVolume);
        Assert.Equal(SeekingMode.Always, user.Editor.PreciseSeeking);
    }

    [Fact]
    public void DamagedSectionsLeaveTheOtherChoicesAvailable()
    {
        using var folder = new TestSettingsFolder();
        var file = new SettingsFile(folder.Path);
        var defaults = file.LoadAsUser().UserSettings;
        File.WriteAllText(folder.FilePath, """
            {
              "UserSettings": {
                "Files": false,
                "Editor": [{ "StartupVolume": 0 }],
                "Saving": { "OutputExtension": ".mov" }
              }
            }
            """);

        var user = file.LoadAsUser().UserSettings;
        Assert.Equal(defaults.Files, user.Files);
        Assert.Equal(defaults.Editor, user.Editor);
        Assert.Equal(VideoExtension.Mov, user.Saving.OutputExtension);

        File.WriteAllText(folder.FilePath, """
            {
              "UserSettings": {
                "Files": { "SortAttribute": "Date", "SortBy": "unknown", "Order": "unknown" },
                "Editor": { "StartupVolume": 0 },
                "Saving": [{ "SaveHistoryEnabled": true }]
              }
            }
            """);
        user = file.LoadAsUser().UserSettings;
        Assert.Equal(SortAttributeEnum.Date, user.Files.SortBy);
        Assert.Equal(0, user.Editor.StartupVolume);
        Assert.Equal(defaults.Saving, user.Saving);
    }

    [Fact]
    public void OldFlatChoicesDoNotSupplyValuesInTheNewSections()
    {
        using var folder = new TestSettingsFolder();
        var file = new SettingsFile(folder.Path);
        var defaults = file.LoadAsUser().UserSettings;
        File.WriteAllText(folder.FilePath, """
            {
              "UserSettings": {
                "PreviousPath": "D:\\Clips",
                "SortKind": "Descending",
                "OutputExtension": ".mov",
                "SaveHistoryEnabled": true,
                "StartupVolume": 0
              },
              "UserSettings:PreciseSeeking": "Always"
            }
            """);

        Assert.Equal(defaults, file.LoadAsUser().UserSettings);
        Assert.True(file.TrySaveSortAttribute(SortAttributeEnum.Size));
        var restarted = new SettingsFile(folder.Path).LoadAsUser().UserSettings;
        Assert.Equal(SortAttributeEnum.Size, restarted.Files.SortBy);
        Assert.Equal(defaults.Files.Order, restarted.Files.Order);
        Assert.Equal(defaults.Saving, restarted.Saving);
        Assert.Equal(defaults.Editor, restarted.Editor);
    }

    [Fact]
    public void RejectsUnsupportedTypesAndSortOrder()
    {
        using var folder = new TestSettingsFolder();
        File.WriteAllText(folder.FilePath, """
            {
              "UserSettings": {
                "Saving": { "OutputExtension": ".bad" },
                "Files": { "SortKind": "99", "SortAttribute": "Size" }
              }
            }
            """);
        var user = new SettingsFile(folder.Path).LoadAsUser().UserSettings;
        Assert.Null(user.Saving.OutputExtension);
        Assert.Equal(SortKindEnum.Ascending, user.Files.Order);
        Assert.Equal(SortAttributeEnum.Size, user.Files.SortBy);
    }

    [Fact]
    public void InvalidVersionDoesNotResetTheSortOrder()
    {
        using var folder = new TestSettingsFolder();
        File.WriteAllText(folder.FilePath, """{"FFmpegSettings":{"TestedVersion":"bad"},"UserSettings":{"Files":{"SortKind":"Descending"}}}""");
        var settings = new SettingsFile(folder.Path).LoadAsUser();
        Assert.Null(settings.FFmpegSettings);
        Assert.Equal(SortKindEnum.Descending, settings.UserSettings.Files.Order);
    }

    [Fact]
    public void RequiresNamesForSortChoices()
    {
        using var folder = new TestSettingsFolder();
        File.WriteAllText(folder.FilePath, """{"UserSettings":{"Files":{"SortKind":"1","SortAttribute":"2"}}}""");
        var settings = new SettingsFile(folder.Path).LoadAsUser();
        Assert.Equal(SortKindEnum.Ascending, settings.UserSettings.Files.Order);
        Assert.Equal(SortAttributeEnum.Name, settings.UserSettings.Files.SortBy);
    }

    [Fact]
    public void SettingsHintResolvesToTheFileUsedByTheApp()
    {
        var paths = SettingsPaths.ForProcess(uiTest: false, elevated: false);
        Assert.NotNull(paths.SettingsDirectory);
        var expected = SettingsFile.GetPath(paths.SettingsDirectory);
        Assert.Equal(expected, Environment.ExpandEnvironmentVariables(SettingsPaths.DefaultFileHint));
        Assert.Throws<ArgumentException>(() => new SettingsFile("relative"));
        Assert.Null(SettingsPaths.ForProcess(uiTest: true, elevated: true).SettingsDirectory);
    }
}
