using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using FlaUI.Core.Tools;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests;

[Collection("UI")]
public sealed class FFmpegSetupTests
{
    private readonly TestClipFixture _clip;

    public FFmpegSetupTests(TestClipFixture clip)
    {
        _clip = clip;
    }

    [UiFact]
    public void RetryOpensTheOriginalClipAfterExternalInstallation()
    {
        using var folder = new FFmpegTestFolder();
        using var app = folder.LaunchSetup(_clip);
        var retry = app.Window.FindFirstDescendant(cf => cf.ByAutomationId("FFmpegRetry"));
        Assert.NotNull(retry);
        Assert.True(app.HasNoActivateStyle);
        var path = app.Window.FindFirstDescendant(cf => cf.ByAutomationId("FFmpegPath"));
        Assert.NotNull(path);
        Assert.Equal(@"%LOCALAPPDATA%\ClipChopper\FFmpeg\bin", path.Name);
        app.Capture("ffmpeg-setup").Dispose();

        retry.Patterns.Invoke.Pattern.Invoke();
        var message = Retry.WhileNull(
            () => app.Window.FindFirstDescendant(cf => cf.ByAutomationId("FFmpegFailure")),
            UiTiming.Timeout,
            UiTiming.PollInterval
        );
        Assert.NotNull(message.Result);
        Assert.True(retry.IsEnabled);

        folder.Install();
        retry.Patterns.Invoke.Pattern.Invoke();
        var editor = app.WaitForEditorAfterSetup();
        editor.WaitUntilOpened(UiTiming.Timeout);

        Assert.Equal(_clip.FileName, editor.ReadState().SelectedFileName);
        Assert.True(editor.IsMuted());
    }
}
