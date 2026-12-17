using ClipChopper.Domain;
using ClipChopper.Editing;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests;

public sealed class PendingOutputTests
{
    public PendingOutputTests()
    {
    }

    [Fact]
    public void LockedDestinationKeepsItsContentsAndLeavesNoTemporaryTrim()
    {
        using var folder = new TestSettingsFolder();
        var path = Path.Combine(folder.Path, "clip.mp4");
        const string previous = "Earlier export";
        File.WriteAllText(path, previous);

        using (var output = new PendingOutput(PlannedFile.Picked(new PickedFile(path), VideoExtension.Mp4, Path.GetRandomFileName())))
        using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            File.WriteAllText(output.TemporaryPath, "New trim");
            var failure = Record.Exception(() => output.Publish());
            Assert.True(failure is IOException or UnauthorizedAccessException);
        }

        Assert.Equal(previous, File.ReadAllText(path));
        Assert.Equal(path, Assert.Single(Directory.GetFiles(folder.Path)));
    }

    [Fact]
    public void QuickTrimKeepsANumberedNameTakenDuringEncoding()
    {
        using var folder = new TestSettingsFolder();
        var path = Path.Combine(folder.Path, "Trimmed part.1.mp4");
        var taken = Path.Combine(folder.Path, "Trimmed part.1 (1).mp4");
        Directory.CreateDirectory(path);
        var target = PlannedFile.Automatic(folder.Path, new OutputName("Trimmed part.1", false),
            VideoExtension.Mp4, DuplicateSuffix.Parentheses, Path.GetRandomFileName(), null);
        using var output = new PendingOutput(target);
        File.WriteAllText(output.TemporaryPath, "New clip");
        File.WriteAllText(taken, "Concurrent clip");

        var result = output.Publish();

        Assert.Equal(Path.Combine(folder.Path, "Trimmed part.1 (2).mp4"), result);
        Assert.Equal("New clip", File.ReadAllText(result));
        Assert.True(Directory.Exists(path));
        Assert.Equal("Concurrent clip", File.ReadAllText(taken));
    }

    [Fact]
    public void FailedEncodeLeavesTheFinishedTrimAndNoPartialCopy()
    {
        using var folder = new TestSettingsFolder();
        var path = Path.Combine(folder.Path, "clip.mp4");
        const string original = "completed trim";
        File.WriteAllText(path, original);

        using (var output = new PendingOutput(PlannedFile.Picked(new PickedFile(path), VideoExtension.Mp4, Path.GetRandomFileName())))
        {
            File.WriteAllText(output.TemporaryPath, "partial copy");
        }

        Assert.Equal(path, Assert.Single(Directory.GetFiles(folder.Path)));
        Assert.Equal(original, File.ReadAllText(path));
    }

    [Fact]
    public void RepeatedDisposalLeavesAReplacementAtTheFormerTemporaryPath()
    {
        using var folder = new TestSettingsFolder();
        var output = new PendingOutput(PlannedFile.Picked(new PickedFile(Path.Combine(folder.Path, "clip.mp4")), VideoExtension.Mp4, Path.GetRandomFileName()));
        output.Dispose();
        Assert.False(File.Exists(output.TemporaryPath));

        const string replacement = "another save";
        File.WriteAllText(output.TemporaryPath, replacement);
        output.Dispose();

        Assert.Equal(replacement, File.ReadAllText(output.TemporaryPath));
    }

    [Fact]
    public void LockedTemporaryFileDoesNotHideTheEncodeFailure()
    {
        using var folder = new TestSettingsFolder();
        var output = new PendingOutput(PlannedFile.Picked(new PickedFile(Path.Combine(folder.Path, "clip.mp4")), VideoExtension.Mp4, Path.GetRandomFileName()));
        var failure = new InvalidOperationException("Encode failed.");
        using (File.Open(output.TemporaryPath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var error = Assert.Throws<InvalidOperationException>(FailEncode);
            Assert.Same(failure, error);
        }

        output.Dispose();
        Assert.True(File.Exists(output.TemporaryPath));

        void FailEncode()
        {
            using (output)
            {
                throw failure;
            }
        }
    }

    [Fact]
    public void MissingTemporaryFileDoesNotAffectOtherFiles()
    {
        using var folder = new TestSettingsFolder();
        var path = Path.Combine(folder.Path, "clip.mp4");
        const string original = "completed trim";
        File.WriteAllText(path, original);
        using (var output = new PendingOutput(PlannedFile.Picked(new PickedFile(path), VideoExtension.Mp4, Path.GetRandomFileName())))
        {
            File.Delete(output.TemporaryPath);
        }

        Assert.Equal(original, File.ReadAllText(path));
    }

    [Fact]
    public void SaveAsKeepsAReplacementThatArrivedDuringEncoding()
    {
        using var folder = new TestSettingsFolder();
        var path = Path.Combine(folder.Path, "clip.mp4");
        File.WriteAllText(path, "old");
        using var output = new PendingOutput(PlannedFile.Picked(new PickedFile(path), VideoExtension.Mp4, Path.GetRandomFileName()));
        File.WriteAllText(output.TemporaryPath, "trim");
        File.Move(path, path + ".bak");
        File.WriteAllText(path, "new");

        Assert.Throws<IOException>(() => output.Publish());
        Assert.Equal("new", File.ReadAllText(path));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TrimCannotReplaceAFileThatAppearedAfterPicking(bool beforeEncoding)
    {
        using var folder = new TestSettingsFolder();
        var path = Path.Combine(folder.Path, "clip.mp4");
        const string other = "another save";
        var selection = new PickedFile(path);
        if (beforeEncoding)
        {
            File.WriteAllText(path, other);
        }
        using (var output = new PendingOutput(PlannedFile.Picked(selection, VideoExtension.Mp4, Path.GetRandomFileName())))
        {
            File.WriteAllText(output.TemporaryPath, "trim");
            if (!beforeEncoding)
            {
                File.WriteAllText(path, other);
            }
            Assert.Throws<IOException>(() => output.Publish());
        }

        Assert.Equal(path, Assert.Single(Directory.GetFiles(folder.Path)));
        Assert.Equal(other, File.ReadAllText(path));
    }
}
