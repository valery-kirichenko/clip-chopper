using ClipChopper.Configuration;
using ClipChopper.Domain.Media;
using ClipChopper.Domain.Output;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests.Settings;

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
        draft.SetOutputExtension(VideoExtension.Mkv);
        Assert.True(preferences.TrySaveNaming(edited));
        Assert.Equal(edited, draft.Settings.Naming);

        var restarted = new SettingsFile(_folder.Path).LoadAsUser();
        Assert.Equal(edited, restarted.NamingSettings);
        Assert.Equal(VideoExtension.Mov, restarted.UserSettings.Saving.OutputExtension);
        Assert.True(preferences.TrySaveAsDefault(draft));
        Assert.Equal(edited, _file.LoadAsUser().NamingSettings);
        Assert.Equal(VideoExtension.Mkv, _file.LoadAsUser().UserSettings.Saving.OutputExtension);
    }

    [Fact]
    public void InvalidEditLeavesTheLastValidTemplateInUse()
    {
        var preferences = new AdvancedSavePreferences(_file.LoadAsUser(), _file);
        var draft = preferences.CreateDraft();
        var good = draft.Settings.Naming with { ShareTemplate = "Share <FILENAME>" };
        Assert.True(preferences.TrySaveNaming(good));

        var bad = good with { ShareTemplate = "<UNKNOWN>" };
        Assert.False(preferences.TrySaveNaming(bad));
        Assert.Equal(good, preferences.Settings.Naming);
        Assert.Equal(good, draft.Settings.Naming);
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
        draft.SetOutputExtension(VideoExtension.Mkv);
        Assert.NotNull(draft.Settings.Naming.ValidationError());

        Assert.True(preferences.TrySaveNaming(defaults));
        Assert.Null(draft.Settings.Naming.ValidationError());
        Assert.Equal(VideoExtension.Mkv, draft.Settings.OutputExtension);
        Assert.Equal(defaults, draft.Settings.Naming);
        Assert.Equal(defaults, _file.LoadAsUser().NamingSettings);
    }

    [Fact]
    public void AFailedNamingWriteKeepsTheOriginalNamesUntilTheRetrySucceeds()
    {
        var preferences = new AdvancedSavePreferences(_file.LoadAsUser(), _file);
        var draft = preferences.CreateDraft();
        Assert.True(_file.TrySavePreviousPath(_folder.Path));
        var edited = draft.Settings.Naming with { TrimTemplate = "Archive <FILENAME>" };
        using (File.OpenRead(_folder.FilePath))
        {
            Assert.False(preferences.TrySaveNaming(edited));
            Assert.Equal(preferences.Settings.Naming, draft.Settings.Naming);
            Assert.NotEqual(edited, draft.Settings.Naming);
        }

        Assert.Equal(preferences.Settings.Naming, _file.LoadAsUser().NamingSettings);
        Assert.True(preferences.TrySaveNaming(edited));
        Assert.Equal(edited, draft.Settings.Naming);
        Assert.Equal(edited, _file.LoadAsUser().NamingSettings);
    }

    public void Dispose() => _folder.Dispose();
}
