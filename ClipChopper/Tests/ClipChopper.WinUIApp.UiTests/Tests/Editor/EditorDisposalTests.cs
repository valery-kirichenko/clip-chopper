using ClipChopper.Configuration;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests.Editor;

[Collection("UI")]
public sealed class EditorDisposalTests
{
    private readonly TestClipFixture _clip;

    public EditorDisposalTests(TestClipFixture clip)
    {
        _clip = clip;
    }

    [UiFact]
    public void DisposalLetsTheEditorSaveItsWindowBeforeExit()
    {
        using var settings = new TestSettingsFolder();
        using (var app = _clip.OpenInAppWithSettings(settings.Path, openClip: false))
        {
            Assert.False(app.HasExited);
            Assert.False(File.Exists(settings.FilePath));
        }

        Assert.NotNull(new SettingsFile(settings.Path).LoadAsUser().WindowSettings);
    }
}
