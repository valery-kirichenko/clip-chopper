using ClipChopper.Editing;
using ClipChopper.Editing.Publication;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests.Export;

public sealed class PendingOutputTests
{
    public PendingOutputTests()
    {
    }

    [Fact]
    public async Task LockedDestinationKeepsItsContentsAndLeavesNoTemporaryTrim()
    {
        using var folder = new TestSettingsFolder();
        var path = Path.Combine(folder.Path, "clip.mp4");
        const string previous = "Earlier export";
        File.WriteAllText(path, previous);
        var picked = new PickedFile(path);

        using var locked = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        var result = await ExportPublication.TrimAsync(folder.Path, picked, progress: null);

        Assert.NotNull(result.Error);
        Assert.Null(result.TrimPath);
        Assert.Equal(previous, File.ReadAllText(path));
        Assert.Equal(path, Assert.Single(Directory.GetFiles(folder.Path)));
    }

    [Fact]
    public async Task QuickTrimKeepsANumberedNameTakenDuringEncoding()
    {
        using var folder = new TestSettingsFolder();
        var path = Path.Combine(folder.Path, "Trimmed part.1.mp4");
        var taken = Path.Combine(folder.Path, "Trimmed part.1 (1).mp4");
        Directory.CreateDirectory(path);
        var competing = new CompetingSave(taken);

        var result = await ExportPublication.TrimAsync(folder.Path, null, competing);

        Assert.Null(result.Error);
        Assert.Equal(Path.Combine(folder.Path, "Trimmed part.1 (2).mp4"), result.TrimPath);
        Assert.NotNull(result.TrimPath);
        using var media = ClipProbe.Probe(result.TrimPath);
        Assert.NotEmpty(media.RootElement.GetProperty("streams").EnumerateArray());
        Assert.True(Directory.Exists(path));
        Assert.Equal(CompetingSave.Contents, File.ReadAllText(taken));
        Assert.Equal(2, Directory.GetFiles(folder.Path).Length);
    }

    [Fact]
    public async Task SaveAsKeepsAReplacementThatArrivedDuringEncoding()
    {
        using var folder = new TestSettingsFolder();
        var path = Path.Combine(folder.Path, "clip.mp4");
        const string previous = "Earlier export";
        File.WriteAllText(path, previous);
        var picked = new PickedFile(path);
        var replacement = new CompetingSave(path);

        var result = await ExportPublication.TrimAsync(folder.Path, picked, replacement);

        Assert.Null(result.TrimPath);
        Assert.NotNull(result.Error);
        Assert.Equal(previous, File.ReadAllText(path + ".bak"));
        Assert.Equal(CompetingSave.Contents, File.ReadAllText(path));
        Assert.Equal(2, Directory.GetFiles(folder.Path).Length);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TrimCannotReplaceAFileThatAppearedAfterPicking(bool beforeEncoding)
    {
        using var folder = new TestSettingsFolder();
        var path = Path.Combine(folder.Path, "clip.mp4");
        var selection = new PickedFile(path);
        if (beforeEncoding)
        {
            File.WriteAllText(path, CompetingSave.Contents);
        }

        var result = await ExportPublication.TrimAsync(folder.Path, selection, beforeEncoding ? null : new CompetingSave(path));

        Assert.NotNull(result.Error);
        Assert.Null(result.TrimPath);
        Assert.Equal(path, Assert.Single(Directory.GetFiles(folder.Path)));
        Assert.Equal(CompetingSave.Contents, File.ReadAllText(path));
    }

    [Fact]
    public async Task StartingTheTrimDoesNotOverwriteAReplacement()
    {
        using var folder = new TestSettingsFolder();
        var writer = new ReplacePendingCopy(folder.Path, ExportStage.Trimming);

        var result = await ExportPublication.TrimAsync(folder.Path, null, writer);

        Assert.Null(result.TrimPath);
        Assert.NotNull(result.Error);
        Assert.NotNull(writer.Replacement);
        Assert.Equal(CompetingSave.Contents, File.ReadAllText(writer.Replacement));
    }

    [Fact]
    public async Task FailedEncodingKeepsAnotherWritersFileAtTheTemporaryPath()
    {
        using var folder = new TestSettingsFolder();
        var trim = Path.Combine(folder.Path, "clip.mkv");
        var writer = new ReplacePendingCopy(folder.Path, ExportStage.Encoding);

        var result = await ExportPublication.SaveWithUnknownBitrateAsync(new PickedFile(trim), writer);

        Assert.Contains("bitrate", result.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(trim, result.TrimPath);
        Assert.Null(result.SharePath);
        Assert.NotNull(writer.Replacement);
        Assert.True(File.Exists(writer.Replacement));
        Assert.Equal(CompetingSave.Contents, File.ReadAllText(writer.Replacement));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task InterruptedCleanupKeepsTheTrimAndReportsTheOriginalError(bool lockCopy)
    {
        using var folder = new TestSettingsFolder();
        var trim = Path.Combine(folder.Path, "clip.mkv");
        using var interruption = new InterruptShareCopy(folder.Path, lockCopy);

        var result = await ExportPublication.SaveWithUnknownBitrateAsync(new PickedFile(trim), interruption);

        Assert.True(interruption.Interrupted);
        Assert.Contains("bitrate", result.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Null(result.SharePath);
        Assert.Equal(trim, result.TrimPath);
        using var media = ClipProbe.Probe(trim);
        Assert.NotEmpty(media.RootElement.GetProperty("streams").EnumerateArray());
    }
}
