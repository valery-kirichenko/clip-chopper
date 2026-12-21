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
        var defaults = _file.LoadAsUser().NamingSettings;
        const string custom = "Match <FILENAME>";
        File.WriteAllText(_folder.FilePath, $$"""
            { "NamingSettings": { "TrimTemplate": "{{custom}}" }, "UserSettings": { "Saving": { "OutputExtension": ".mov" } } }
            """);
        var preferences = new AdvancedSavePreferences(_file.LoadAsUser(), _file);
        var draft = preferences.CreateDraft();
        Assert.Equal(defaults with { TrimTemplate = custom }, draft.Settings.Naming);
        var edited = new NamingSettings("Cut <FILENAME>", "Share_<START:yyyyMMdd>", DuplicateSuffix.Underscore);
        draft.SetNaming(edited);

        Assert.Equal(edited, draft.Settings.Naming);
        Assert.Equal(custom, _file.LoadAsUser().NamingSettings.TrimTemplate);
        Assert.True(preferences.TrySaveAsDefault(draft));

        var restarted = new SettingsFile(_folder.Path).LoadAsUser();
        Assert.Equal(edited, restarted.NamingSettings);
        Assert.Equal(VideoExtension.Mov, restarted.UserSettings.Saving.OutputExtension);
    }

    [Fact]
    public void InvalidEditStaysVisibleWithoutReplacingTheLastValidTemplate()
    {
        var preferences = new AdvancedSavePreferences(_file.LoadAsUser(), _file);
        var draft = preferences.CreateDraft();
        var good = draft.Settings.Naming with { ShareTemplate = "Share <FILENAME>" };
        draft.SetNaming(good);
        Assert.True(preferences.TrySaveAsDefault(draft));

        var bad = good with { ShareTemplate = "<UNKNOWN>" };
        draft.SetNaming(bad);
        Assert.False(preferences.TrySaveAsDefault(draft));
        Assert.Equal(good, preferences.Settings.Naming);
        Assert.Equal(bad, draft.Settings.Naming);
        Assert.NotNull(draft.NamingError);
        Assert.Equal(good, _file.LoadAsUser().NamingSettings);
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
        var defaults = _file.LoadAsUser().NamingSettings;
        File.WriteAllText(_folder.FilePath, $$"""{"NamingSettings":{{section}} }""");
        var preferences = new AdvancedSavePreferences(_file.LoadAsUser(), _file);
        var draft = preferences.CreateDraft();
        Assert.NotNull(draft.NamingError);

        draft.SetNaming(defaults);
        Assert.True(preferences.TrySaveAsDefault(draft));
        Assert.Null(draft.NamingError);
        Assert.Equal(defaults, _file.LoadAsUser().NamingSettings);
    }

    [Fact]
    public void AFailedNamingWriteRemainsVisibleUntilTheRetrySucceeds()
    {
        var preferences = new AdvancedSavePreferences(_file.LoadAsUser(), _file);
        var draft = preferences.CreateDraft();
        Assert.True(_file.TrySavePreviousPath(_folder.Path));
        var edited = draft.Settings.Naming with { TrimTemplate = "Archive <FILENAME>" };
        using (File.OpenRead(_folder.FilePath))
        {
            draft.SetNaming(edited);
            Assert.False(preferences.TrySaveAsDefault(draft));
            Assert.Equal(edited, draft.Settings.Naming);
            Assert.NotEqual(edited, preferences.Settings.Naming);
        }

        draft.SetOutputExtension(VideoExtension.Mov);
        Assert.True(preferences.TrySaveAsDefault(draft));
        Assert.Equal(VideoExtension.Mov, _file.LoadAsUser().UserSettings.Saving.OutputExtension);
        Assert.Equal(edited, _file.LoadAsUser().NamingSettings);
    }

    public void Dispose() => _folder.Dispose();
}
