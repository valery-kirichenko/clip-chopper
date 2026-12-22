using ClipChopper.Configuration;
using ClipChopper.FFmpegSetup;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using FlaUI.Core.Definitions;
using FlaUI.Core.Tools;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests.FFmpeg;

[Collection("UI")]
public sealed class FFmpegSetupTests
{
    private readonly TestClipFixture _clip;

    public FFmpegSetupTests(TestClipFixture clip)
    {
        _clip = clip;
    }

    [UiFact]
    public void DownloadRespectsTheConfiguredVersionAndKeepsExistingFiles()
    {
        using var folder = new FFmpegTestFolder();
        File.WriteAllText(folder.ConfigPath, System.Text.Json.JsonSerializer.Serialize(new
        {
            FFmpegSettings = new { DownloadVersion = FFmpegTestFolder.SampleVersion },
        }));
        Directory.CreateDirectory(folder.Bin);
        var existing = Path.Combine(folder.Bin, "keep.txt");
        File.WriteAllText(existing, "keep");
        using var app = folder.LaunchSetup(_clip);
        var source = app.Window.FindFirstDescendant(cf => cf.ByAutomationId(FFmpegSetupIds.Source));
        Assert.NotNull(source);
        Assert.Contains(FFmpegTestFolder.SampleVersion, source.Name);
        var choose = app.Window.FindFirstDescendant(cf => cf.ByAutomationId(FFmpegSetupIds.Choose));
        var install = app.Window.FindFirstDescendant(cf => cf.ByAutomationId(FFmpegSetupIds.Install));
        Assert.NotNull(choose);
        Assert.NotNull(install);
        install.Patterns.Invoke.Pattern.Invoke();
        var message = Retry.WhileNull(
            () => app.Window.FindFirstDescendant(cf => cf.ByAutomationId(FFmpegSetupIds.Failure)),
            UiTiming.Timeout,
            UiTiming.PollInterval
        );
        Assert.NotNull(message.Result);
        Assert.Equal("keep", File.ReadAllText(existing));
        Assert.True(choose.IsEnabled);
        Assert.True(install.IsEnabled);
    }

    [UiFact]
    public void SetupAndRetryUseTheConfiguredFolderAndTestedVersion()
    {
        const string relativeFolder = @"Video tools\shared\bin";
        const string testedVersion = FFmpegTestFolder.SampleVersion;
        using var folder = new FFmpegTestFolder();
        folder.Configure(relativeFolder, testedVersion);
        using var app = folder.LaunchSetup(_clip);

        var path = app.Window.FindFirstDescendant(cf => cf.ByAutomationId(FFmpegSetupIds.Path));
        Assert.NotNull(path);
        Assert.Equal(folder.Bin, path.Name);
        var version = app.Window.FindFirstDescendant(cf => cf.ByAutomationId(FFmpegSetupIds.TestedVersion));
        Assert.NotNull(version);
        Assert.Contains(testedVersion, version.Name);

        folder.Install();
        var retry = app.Window.FindFirstDescendant(cf => cf.ByAutomationId(FFmpegSetupIds.Retry));
        Assert.NotNull(retry);
        retry.Patterns.Invoke.Pattern.Invoke();
        var editor = app.WaitForEditorAfterSetup();
        editor.WaitUntilOpened(UiTiming.Timeout);
        Assert.Equal(_clip.FileName, editor.ReadState().SelectedFileName);
    }

    [UiFact]
    public void RetryReadsTheRepairedConfiguration()
    {
        using var folder = new FFmpegTestFolder();
        File.WriteAllText(folder.ConfigPath, "{");
        using var app = folder.LaunchSetup(_clip);
        var error = app.Window.FindFirstDescendant(cf => cf.ByAutomationId(FFmpegSetupIds.Failure));
        Assert.NotNull(error);
        Assert.Contains(SettingsPaths.DefaultFileHint, error.Name);

        folder.Configure(@"Media\bin", FFmpegTestFolder.SampleVersion);
        var retry = app.Window.FindFirstDescendant(cf => cf.ByAutomationId(FFmpegSetupIds.Retry));
        Assert.NotNull(retry);
        retry.Patterns.Invoke.Pattern.Invoke();

        var path = Retry.WhileNull(
            () => app.Window.FindFirstDescendant(cf => cf.ByAutomationId(FFmpegSetupIds.Path)),
            UiTiming.Timeout,
            UiTiming.PollInterval
        );
        Assert.Equal(folder.Bin, path.Result?.Name);
    }

    [UiFact]
    public void RetryOpensTheOriginalClipAfterExternalInstallation()
    {
        using var folder = new FFmpegTestFolder();
        using var app = folder.LaunchSetup(_clip);
        var retry = app.Window.FindFirstDescendant(cf => cf.ByAutomationId(FFmpegSetupIds.Retry));
        Assert.NotNull(retry);
        Assert.True(app.HasNoActivateStyle);
        var path = app.Window.FindFirstDescendant(cf => cf.ByAutomationId(FFmpegSetupIds.Path));
        Assert.NotNull(path);
        Assert.Equal(folder.Bin, path.Name);
        var instructions = app.Window.FindFirstDescendant(cf => cf.ByAutomationId(FFmpegSetupIds.CopyInstructions));
        Assert.NotNull(instructions);
        Assert.Contains(retry.Name, instructions.Name);
        app.Capture("ffmpeg-setup").Dispose();

        retry.Patterns.Invoke.Pattern.Invoke();
        var message = Retry.WhileNull(
            () => app.Window.FindFirstDescendant(cf => cf.ByAutomationId(FFmpegSetupIds.Failure)),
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

    [UiFact]
    public void DeveloperBuildTakesPrecedenceOverASavedBuildThatCannotLoad()
    {
        using var folder = new FFmpegTestFolder();
        folder.Install();
        folder.BreakNativeLoad();
        Assert.True(FFmpegBinaries.IsCompatible(folder.Bin));
        var selected = folder.SelectExternalBuild();
        var root = Path.GetDirectoryName(folder.ConfigPath);
        Assert.NotNull(root);

        using var editor = _clip.OpenInAppWithSettings(root);

        Assert.Equal(_clip.FileName, editor.Page.ReadState().SelectedFileName);
        Assert.Equal(selected, folder.Settings.ExistingFolder);
    }

    [UiTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void NativeLoadFailureGivesRecoveryStepsWithoutRetry(bool selected)
    {
        using var folder = new FFmpegTestFolder();
        folder.Install();
        folder.BreakNativeLoad();
        Assert.True(FFmpegBinaries.IsCompatible(folder.Bin));
        var failedFolder = selected ? folder.SelectExternalBuild() : folder.Bin;
        using (var app = folder.LaunchSetup(_clip))
        {
            CheckRecoveryInstructions(app, failedFolder, selected);
        }

        if (selected)
        {
            folder.Configure(folder.Settings.UserFolder, FFmpegTestFolder.SampleVersion);
            Assert.Null(folder.Settings.ExistingFolder);
        }

        folder.Install();
        using var restored = folder.LaunchSetup(_clip);
        restored.Page.WaitUntilOpened(UiTiming.Timeout);
        Assert.Equal(_clip.FileName, restored.Page.ReadState().SelectedFileName);
    }

    private static void CheckRecoveryInstructions(ClipChopperApp app, string failedFolder, bool selected)
    {
        var failure = app.Window.FindFirstDescendant(cf => cf.ByAutomationId(FFmpegSetupIds.Failure));
        Assert.NotNull(failure);
        Assert.Equal(selected, failure.Name.Contains(SettingsPaths.DefaultFileHint));
        AssertRecoveryOrder(failure.Name, selected ? nameof(FFmpegSettings.ExistingFolder) : "replace");
        var path = app.Window.FindFirstDescendant(cf => cf.ByAutomationId(FFmpegSetupIds.Path));
        Assert.NotNull(path);
        Assert.Equal(failedFolder, path.Name);
        var retry = app.Window.FindFirstDescendant(cf => cf.ByAutomationId(FFmpegSetupIds.Retry));
        Assert.NotNull(retry);
        Assert.False(retry.IsEnabled);
        var texts = app.Window.FindAllDescendants(cf => cf.ByControlType(ControlType.Text));
        Assert.DoesNotContain(texts, text => text.Name != retry.Name && text.Name.Contains(retry.Name, StringComparison.OrdinalIgnoreCase));
        var instructions = app.Window.FindFirstDescendant(cf => cf.ByAutomationId(FFmpegSetupIds.CopyInstructions));
        if (selected)
        {
            Assert.Null(instructions);
        }
        else
        {
            Assert.NotNull(instructions);
            AssertRecoveryOrder(instructions.Name, "copy");
        }
    }

    private static void AssertRecoveryOrder(string text, string action)
    {
        var close = text.IndexOf("close", StringComparison.OrdinalIgnoreCase);
        var repair = text.IndexOf(action, StringComparison.OrdinalIgnoreCase);
        var restart = text.IndexOf("restart", StringComparison.OrdinalIgnoreCase);
        Assert.True(close >= 0 && close < repair && repair < restart, text);
    }
}
