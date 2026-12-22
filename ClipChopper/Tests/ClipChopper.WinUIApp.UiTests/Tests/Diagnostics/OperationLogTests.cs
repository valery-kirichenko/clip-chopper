using ClipChopper.Configuration;
using ClipChopper.Domain;
using ClipChopper.Editing;
using ClipChopper.Editing.Encoding;
using ClipChopper.FFmpegSetup;
using ClipChopper.Logging;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests.Diagnostics;

public sealed class OperationLogTests
{
    public OperationLogTests()
    {
    }

    [Fact]
    public void OnlyFixedFieldsSurviveAWriteFailure()
    {
        using var folder = new TestSettingsFolder();
        using var log = new OperationLog(folder.Path);
        var error = new UnauthorizedAccessException("ffmpeg -i C:\\private\\video.mp4\r\nfake event");
        var save = Guid.NewGuid();

        log.Failed(Operation.ShareCopy, error, save, exitCode: null);

        var line = Assert.Single(File.ReadAllLines(Path.Combine(folder.Path, "logs", "operations.log")));
        Assert.Matches(@"^\d{4}-\d\d-\d\dT[\d:.]+Z Error version=[\d.]+ ", line);
        Assert.EndsWith(
            $" ShareCopy failed save={save:N} reason=AccessDenied exception=UnauthorizedAccessException hresult=0x{error.HResult:X8}",
            line
        );
        Assert.DoesNotContain("private", line);
    }

    [Fact]
    public void RotationLimitsTheNumberAndSizeOfFilesAcrossRestarts()
    {
        using var folder = new TestSettingsFolder();
        var directory = Directory.CreateDirectory(Path.Combine(folder.Path, "logs"));
        const int limit = 1024 * 1024;
        for (var index = 0; index < 6; index++)
        {
            using var log = new OperationLog(folder.Path);
            log.Succeeded(Operation.Startup);
            var current = Assert.Single(directory.GetFiles(), file => file.Length < limit);
            using var stream = current.OpenWrite();
            stream.SetLength(limit);
        }

        using var last = new OperationLog(folder.Path);
        last.Succeeded(Operation.Exit);
        var files = directory.GetFiles();
        Assert.Equal(3, files.Length);
        Assert.All(files, file => Assert.InRange(file.Length, 1, limit));
        var newest = Assert.Single(files, file => file.Length < limit);
        Assert.Contains("Exit succeeded", File.ReadAllText(newest.FullName));
    }

    [Fact]
    public async Task LockedLogPreservesTheSaveErrorAndRecoversAfterUnlock()
    {
        using var folder = new TestSettingsFolder();
        using var log = new OperationLog(folder.Path);
        log.Succeeded(Operation.Startup);
        var path = Path.Combine(folder.Path, "logs", "operations.log");
        var original = File.ReadAllText(path);
        var source = VideoFile.FromFile(new FileInfo(Path.Combine(folder.Path, "private.mp4")));
        Assert.NotNull(source);
        var file = new SettingsFile(null);
        var settings = new AdvancedSavePreferences(file.LoadAsUser(), file).Settings;
        using var encoders = new EncoderCheck(folder.Path, []);
        var export = new ClipExport(source, settings, false, encoders, log);
        var range = new EncodingRange(TimeSpan.Zero, TimeSpan.Zero, TimeSpan.FromSeconds(1));
        var streams = new ClipStreams([0], [], [], []);

        var expected = await Assert.ThrowsAsync<InvalidOperationException>(() => export.PreviewAsync(range, streams, null));
        using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var result = await export.SaveAsync(range, streams, null, null, progress: null);
            Assert.Equal(expected.Message, result.Error);
        }

        Assert.Equal(original, File.ReadAllText(path));
        log.Succeeded(Operation.Exit);
        Assert.Contains("Exit succeeded", File.ReadAllText(path));
    }

    [Fact]
    public void UnwritableLogDoesNotPreventSettingsRecovery()
    {
        using var folder = new TestSettingsFolder();
        var blocked = Path.Combine(folder.Path, "logs");
        File.WriteAllText(blocked, "Keep this file");
        File.WriteAllText(folder.FilePath, "{");
        var paths = new SettingsPaths(folder.Path, folder.Path);
        using var log = new OperationLog(paths.SettingsDirectory);

        var result = FFmpegStartup.Start(paths, false, _ => throw new InvalidOperationException(), log);

        Assert.Equal(FFmpegRecovery.RepairSettings, Assert.IsType<FFmpegSetupRequired>(result).Recovery);
        Assert.Equal("Keep this file", File.ReadAllText(blocked));
    }
}
