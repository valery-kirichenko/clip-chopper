using ClipChopper.Configuration;
using ClipChopper.Domain;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests;

public sealed class NamingSettingsTests : IDisposable
{
    private readonly TestSettingsFolder _folder = new();
    private readonly SettingsFile _file;

    public NamingSettingsTests()
    {
        _file = new SettingsFile(_folder.Path);
    }

    [Fact]
    public void PartialOverridesKeepTheOtherDefaultsAndEditsSurviveRestart()
    {
        var defaults = _file.Load(elevated: false).NamingSettings;
        const string custom = "Match <FILENAME>";
        File.WriteAllText(_folder.FilePath, $$"""
            { "NamingSettings": { "TrimTemplate": "{{custom}}" }, "UserSettings": { "OutputExtension": ".mov" } }
            """);
        var preferences = new AdvancedSavePreferences(_file.Load(elevated: false), _file);
        Assert.Equal(defaults with { TrimTemplate = custom }, preferences.Settings.Naming);
        var edited = new NamingSettings("Cut <FILENAME>", "Share_<START:yyyyMMdd>", DuplicateSuffix.Underscore);
        preferences.SetNaming(edited);

        Assert.Equal(edited, preferences.Settings.Naming);
        Assert.Equal(custom, _file.Load(elevated: false).NamingSettings.TrimTemplate);
        preferences.SaveNaming();

        var restarted = new SettingsFile(_folder.Path).Load(elevated: false);
        Assert.Equal(edited, restarted.NamingSettings);
        Assert.Equal(VideoExtension.Mov, restarted.UserSettings.OutputExtension);
    }

    [Fact]
    public void InvalidEditStaysVisibleWithoutReplacingTheLastValidTemplate()
    {
        var preferences = new AdvancedSavePreferences(_file.Load(elevated: false), _file);
        var good = preferences.Settings.Naming with { ShareTemplate = "Share <FILENAME>" };
        preferences.SetNaming(good);
        preferences.SaveNaming();

        var bad = good with { ShareTemplate = "<UNKNOWN>" };
        preferences.SetNaming(bad);
        preferences.SaveNaming();
        Assert.Equal(bad, preferences.Settings.Naming);
        Assert.NotNull(preferences.NamingError);
        Assert.Equal(good, _file.Load(elevated: false).NamingSettings);
    }

    [Theory]
    [InlineData("""{"TrimTemplate":""}""")]
    [InlineData("""{"ShareTemplate":null}""")]
    [InlineData("""{"ShareTemplate":"<START:HH:mm>"}""")]
    [InlineData("""{"ShareTemplate":"clip_<START:HHmmK>"}""")]
    [InlineData("""{"TrimTemplate":["clip"]}""")]
    [InlineData("""{"Suffix":"unsupported"}""")]
    [InlineData("""{"Suffix":"Parentheses,Underscore"}""")]
    [InlineData("""["clip"]""")]
    [InlineData("false")]
    public void InvalidOverridesRequireCorrectionInsteadOfChoosingAnotherName(string section)
    {
        var defaults = _file.Load(elevated: false).NamingSettings;
        File.WriteAllText(_folder.FilePath, $$"""{"NamingSettings":{{section}} }""");
        var preferences = new AdvancedSavePreferences(_file.Load(elevated: false), _file);
        Assert.NotNull(preferences.NamingError);

        preferences.SetNaming(defaults);
        preferences.SaveNaming();
        Assert.Null(preferences.NamingError);
        Assert.Equal(defaults, _file.Load(elevated: false).NamingSettings);
    }

    [Fact]
    public void AFailedNamingWriteRemainsVisibleUntilTheRetrySucceeds()
    {
        var preferences = new AdvancedSavePreferences(_file.Load(elevated: false), _file);
        preferences.SetOutputExtension(VideoExtension.Mkv);
        var edited = preferences.Settings.Naming with { TrimTemplate = "Archive <FILENAME>" };
        using (File.OpenRead(_folder.FilePath))
        {
            preferences.SetNaming(edited);
            preferences.SaveNaming();
            Assert.True(preferences.HasUnsavedOutput);
        }

        preferences.SetOutputExtension(VideoExtension.Mov);
        Assert.True(preferences.HasUnsavedOutput);
        preferences.SaveNaming();
        Assert.False(preferences.HasUnsavedOutput);
        Assert.Equal(edited, _file.Load(elevated: false).NamingSettings);
    }

    public void Dispose() => _folder.Dispose();
}
