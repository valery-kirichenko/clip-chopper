using ClipChopper.Configuration;
using ClipChopper.Domain;
using ClipChopper.Editing;
using ClipChopper.Logging;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests;

public sealed class EditingTests
{
    public EditingTests()
    {
    }

    [Fact]
    public void SwitchingRecordingsWhileHoldingShiftPreservesTheSavedMode()
    {
        using var folder = new TestSettingsFolder();
        var file = new SettingsFile(folder.Path);
        var editor = new EditorSession(file.LoadAsUser().UserSettings.Editor, file);
        var shortClip = TimeSpan.FromSeconds(10);
        var longClip = TimeSpan.FromMinutes(10);

        Assert.True(editor.SeekPrecisely(shortClip));
        Assert.False(editor.SeekPrecisely(TimeSpan.FromMinutes(1)));
        editor.SetShift(true);
        Assert.True(editor.SeekPrecisely(longClip));
        editor.SetShift(false);
        Assert.False(editor.SeekPrecisely(longClip));

        editor.SetShift(true);
        Assert.True(editor.SeekPrecisely(longClip));
        Assert.True(editor.SeekPrecisely(shortClip));
        editor.SetShift(false);
        Assert.True(editor.SeekPrecisely(shortClip));
        Assert.False(editor.SeekPrecisely(longClip));

        Assert.True(editor.TrySave(editor.Settings with { PreciseSeeking = SeekingMode.Always }));
        editor.SetShift(true);
        Assert.True(editor.SeekPrecisely(shortClip));
        editor.SetShift(false);
        Assert.True(editor.SeekPrecisely(longClip));
        Assert.Equal(SeekingMode.Always, file.LoadAsUser().UserSettings.Editor.PreciseSeeking);
    }

    [Fact]
    public void LosingFocusDuringShiftClearsOnlyTemporaryPrecision()
    {
        using var folder = new TestSettingsFolder();
        var file = new SettingsFile(folder.Path);
        var editor = new EditorSession(file.LoadAsUser().UserSettings.Editor, file);
        var recording = TimeSpan.FromMinutes(5);
        editor.SetShift(true);
        Assert.True(editor.SeekPrecisely(recording));
        Assert.True(editor.TrySave(editor.Settings with { StartupVolume = 0 }));
        Assert.Equal(SeekingMode.Auto, file.LoadAsUser().UserSettings.Editor.PreciseSeeking);

        editor.Deactivate();
        Assert.False(editor.SeekPrecisely(recording));
        Assert.True(editor.TrySave(editor.Settings with { PreciseSeeking = SeekingMode.Always }));
        editor.SetShift(true);
        editor.Deactivate();
        Assert.True(editor.SeekPrecisely(recording));
        Assert.True(editor.TrySave(editor.Settings with { PreciseSeeking = SeekingMode.Auto }));
        Assert.False(editor.SeekPrecisely(recording));
    }

    [Fact]
    public async Task EmptyCropIsRejectedBeforeEncoderLookup()
    {
        using var folder = new TestSettingsFolder();
        var source = VideoFile.FromFile(new FileInfo(Path.Combine(folder.Path, "video.mp4")));
        Assert.NotNull(source);
        var file = new SettingsFile(null);
        var preferences = new AdvancedSavePreferences(file.LoadAsUser(), file);
        using var encoders = new EncoderCheck(folder.Path, []);
        using var log = new OperationLog(settingsDirectory: null);
        var export = new ClipExport(source, preferences.Settings, crop: true, encoders, log);
        var result = await export.SaveAsync(
            new EncodingRange(TimeSpan.Zero, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10)),
            new ClipStreams([0], [], [], []),
            new CropRegion(0, 0, 50, 50, false),
            pickedFile: null,
            progress: null,
            cancellationToken: CancellationToken.None
        );

        Assert.Contains("crop", result.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Null(result.UnavailableEncoder);
        Assert.Empty(Directory.GetFiles(folder.Path));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SaveAsCannotReplaceTheSourceThroughAnotherPath(bool extendedPath)
    {
        using var folder = new TestSettingsFolder();
        var path = Path.Combine(folder.Path, "video.mp4");
        const string original = "Source recording";
        File.WriteAllText(path, original);
        var video = VideoFile.FromFile(new FileInfo(path));
        Assert.NotNull(video);
        var file = new SettingsFile(null);
        var preferences = new AdvancedSavePreferences(file.LoadAsUser(), file);
        using var encoders = new EncoderCheck(folder.Path, []);
        var copy = preferences.Settings with { Video = preferences.Settings.Video with { Reencode = false } };
        using var log = new OperationLog(settingsDirectory: null);
        var export = new ClipExport(video, copy, crop: false, encoders, log);
        var result = await export.SaveAsync(
            new EncodingRange(TimeSpan.Zero, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10)),
            new ClipStreams([0], [], [], []),
            null,
            new PickedFile(extendedPath ? @"\\?\" + path : Path.ChangeExtension(path, ".MP4")),
            progress: null,
            cancellationToken: CancellationToken.None
        );

        Assert.Contains("source", result.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Null(result.UnavailableEncoder);
        Assert.Equal(original, File.ReadAllText(path));
    }

    [Fact]
    public async Task CompressedSaveOffersAllContainersAndRejectsUnsupportedTypesAndLateMarks()
    {
        using var folder = new TestSettingsFolder();
        var video = VideoFile.FromFile(new FileInfo(Path.Combine(folder.Path, "part.1.mkv")));
        Assert.NotNull(video);
        var file = new SettingsFile(null);
        var preferences = new AdvancedSavePreferences(file.LoadAsUser(), file);
        var settings = preferences.Settings with
        {
            Video = preferences.Settings.Video with { Reencode = true },
            Share = new ShareSettings(SeparateFile: false),
            Naming = preferences.Settings.Naming with { ShareTemplate = "<FILENAME>.share" },
            OutputExtension = VideoExtension.Mkv,
        };
        using var encoders = new EncoderCheck(folder.Path, []);
        using var log = new OperationLog(settingsDirectory: null);
        var export = new ClipExport(video, settings, crop: false, encoders, log);
        Assert.Equal("part.1.share.mp4", export.SuggestedName);
        Assert.Equal(VideoExtension.All, export.FileTypes);

        var marks = new EncodingRange(TimeSpan.Zero, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10));
        var streams = new ClipStreams([0], [], [], []);
        var invalidType = await export.SaveAsync(
            marks,
            streams,
            null,
            new PickedFile(Path.Combine(folder.Path, "clip.avi")),
            progress: null,
            cancellationToken: CancellationToken.None
        );
        Assert.Contains("supported", invalidType.Error);
        var late = await export.SaveAsync(
            marks with { Stop = TimeSpan.FromSeconds(11) },
            streams,
            null,
            null,
            progress: null,
            cancellationToken: CancellationToken.None
        );
        Assert.Contains("marks", late.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(Directory.GetFiles(folder.Path));
    }

    [Theory]
    [InlineData("<unknown>")]
    [InlineData("<START:HH:mm>")]
    [InlineData("")]
    public async Task InvalidSecondNameStopsBothOutputsBeforeTheTrim(string template)
    {
        using var folder = new TestSettingsFolder();
        var source = VideoFile.FromFile(new FileInfo(Path.Combine(folder.Path, "clip.mp4")));
        Assert.NotNull(source);
        var file = new SettingsFile(null);
        var preferences = new AdvancedSavePreferences(file.LoadAsUser(), file);
        var settings = preferences.Settings with
        {
            Video = preferences.Settings.Video with { Reencode = true },
            Share = new ShareSettings(SeparateFile: true),
            Naming = preferences.Settings.Naming with { ShareTemplate = template },
        };
        using var encoders = new EncoderCheck(folder.Path, []);
        using var log = new OperationLog(settingsDirectory: null);
        var export = new ClipExport(source, settings, false, encoders, log);
        var range = new EncodingRange(TimeSpan.Zero, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5));
        var streams = new ClipStreams([0], [], [], []);

        var failure = await Assert.ThrowsAsync<ArgumentException>(() => export.PreviewAsync(range, streams, null));
        var result = await export.SaveAsync(range, streams, null, null, progress: null, cancellationToken: CancellationToken.None);
        Assert.Equal(failure.Message, result.Error);
        Assert.Null(result.TrimPath);
        Assert.Empty(Directory.GetFiles(folder.Path));
    }

    [Fact]
    public async Task NeitherPreviewNorSaveRecreatesAMissingOutputFolder()
    {
        using var folder = new TestSettingsFolder();
        var source = VideoFile.FromFile(new FileInfo(Path.Combine(folder.Path, "video.mp4")));
        Assert.NotNull(source);
        var file = new SettingsFile(null);
        var settings = new AdvancedSavePreferences(file.LoadAsUser(), file).Settings;
        using var encoders = new EncoderCheck(folder.Path, []);
        using var log = new OperationLog(settingsDirectory: null);
        var missing = SaveFolder.FromPath(Path.Combine(folder.Path, "missing"));
        var export = new ClipExport(source, settings with { OutputFolder = missing }, false, encoders, log);
        var range = new EncodingRange(TimeSpan.Zero, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5));
        var streams = new ClipStreams([0], [], [], []);

        var failure = await Assert.ThrowsAsync<DirectoryNotFoundException>(() => export.PreviewAsync(range, streams, null));
        var result = await export.SaveAsync(range, streams, null, null, progress: null, cancellationToken: CancellationToken.None);
        Assert.Equal(failure.Message, result.Error);
        Assert.Empty(Directory.GetFileSystemEntries(folder.Path));
    }

    [Fact]
    public void FolderListsOnlyVideosInTheRequestedOrder()
    {
        using var folder = new TestSettingsFolder();
        File.WriteAllText(Path.Combine(folder.Path, "a.MOV"), "small");
        File.WriteAllText(Path.Combine(folder.Path, "b.mkv"), "much larger");
        File.WriteAllText(Path.Combine(folder.Path, "c.mp4.txt"), "not a recording");
        var directory = new DirectoryInfo(folder.Path);

        File.WriteAllText(Path.Combine(folder.Path, "c.mp4"), "mid");
        var today = DateTime.UtcNow.Date;
        File.SetLastWriteTimeUtc(Path.Combine(folder.Path, "a.MOV"), today);
        File.SetLastWriteTimeUtc(Path.Combine(folder.Path, "c.mp4"), today.AddDays(-1));
        File.SetLastWriteTimeUtc(Path.Combine(folder.Path, "b.mkv"), today.AddDays(-2));

        CheckOrder(SortAttributeEnum.Name, ["a.MOV", "b.mkv", "c.mp4"]);
        CheckOrder(SortAttributeEnum.Size, ["c.mp4", "a.MOV", "b.mkv"]);
        CheckOrder(SortAttributeEnum.Date, ["b.mkv", "c.mp4", "a.MOV"]);

        void CheckOrder(SortAttributeEnum sort, string[] expected)
        {
            var ascending = VideoFile.InFolder(directory, sort, SortKindEnum.Ascending);
            Assert.Equal(expected, ascending.Select(file => file.Name));
            var descending = VideoFile.InFolder(directory, sort, SortKindEnum.Descending);
            Assert.Equal(expected.Reverse(), descending.Select(file => file.Name));
        }
    }
}
