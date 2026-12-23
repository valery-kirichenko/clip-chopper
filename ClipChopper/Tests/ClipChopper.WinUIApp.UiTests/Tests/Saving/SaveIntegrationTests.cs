using System.Text.Json;
using ClipChopper.Configuration;
using ClipChopper.Domain;
using ClipChopper.Domain.Media;
using ClipChopper.Domain.Output;
using ClipChopper.Domain.Selection;
using ClipChopper.Editing;
using ClipChopper.Editing.Encoding;
using ClipChopper.Editing.Planning;
using ClipChopper.Editing.Publication;
using ClipChopper.Logging;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using FFMpegCore;
using Xunit;
using static ClipChopper.WinUIApp.UiTests.Infrastructure.ClipProbe;
using static ClipChopper.WinUIApp.UiTests.Infrastructure.TestClipFixture;

namespace ClipChopper.WinUIApp.UiTests.Tests.Saving;

public sealed class SaveIntegrationTests
{
    private readonly AppSettings _settings;

    public SaveIntegrationTests()
    {
        _settings = new SettingsFile(null).LoadAsUser();
    }

    [HardwareFact]
    [Trait("Hardware", "NVENC")]
    public Task NvidiaEncoderCutsAndMixesTwoTracksIntoAnHevcShare()
    {
        RunSafety.ThrowIfStopped();
        return CutAndEncodeAsync(_settings.VideoSettings with { Reencode = true });
    }

    [Fact]
    public Task SoftwareEncoderCutsAndMixesTwoTracksIntoAnHevcShare()
    {
        var software = _settings.VideoSettings.WithEncoder(VideoEncoder.X265, _settings.VideoPresets) with { Reencode = true, Preset = "ultrafast" };
        return CutAndEncodeAsync(software);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SaveAndSaveAsRespectTheHistoryChoiceForMatchingNamesInDifferentFolders(bool enabled)
    {
        using var user = new TestSettingsFolder();
        using var clip = new TestClipFixture(twoAudioTracks: false);
        using var other = new TestSettingsFolder();
        var copy = Path.Combine(other.Path, clip.FileName);
        File.Copy(clip.ClipPath, copy);
        var first = VideoFile.FromFile(new FileInfo(clip.ClipPath));
        var second = VideoFile.FromFile(new FileInfo(copy));
        Assert.NotNull(first);
        Assert.NotNull(second);
        var oldHistory = SavedOutput.HistoryPath(other.Path);
        const string oldLine = "{\"ClipChopper\":1,\"Source\":\"old.mp4\",\"Output\":\"earlier.mp4\"}\n";
        File.WriteAllText(oldHistory, oldLine);
        var options = new
        {
            UserSettings = new { Saving = new { SaveHistoryEnabled = enabled } },
        };
        File.WriteAllText(user.FilePath, JsonSerializer.Serialize(options));
        var file = new SettingsFile(user.Path);
        var settings = new AdvancedSavePreferences(file.LoadAsUser(), file).Settings;
        using var encoders = new EncoderCheck(TestPaths.FFmpegDirectory, []);
        var range = new EncodingRange(TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(7), TimeSpan.FromSeconds(10));
        var streams = new ClipStreams([0], [1], [], []);
        var previous = GlobalFFOptions.Current;
        GlobalFFOptions.Configure(new FFOptions { BinaryFolder = TestPaths.FFmpegDirectory });
        try
        {
            var before = DateTime.UtcNow;
            using var log = new OperationLog(settingsDirectory: null);
            var automatic = new ClipExport(first, settings, false, encoders, log);
            var saved = await RunSafety.WaitForSaveAsync(
                automatic.SaveAsync(range, streams, null, null, progress: null)
            );
            Assert.Null(saved.Error);
            Assert.Null(saved.HistoryWarning);
            Assert.NotNull(saved.TrimPath);
            Assert.Null(saved.SharePath);
            var destination = Path.Combine(other.Path, Path.GetFileName(saved.TrimPath));
            var manual = new ClipExport(second, settings, false, encoders, log);
            var picked = new PickedFile(destination);
            var result = await RunSafety.WaitForSaveAsync(
                manual.SaveAsync(range, streams, null, picked, progress: null)
            );
            Assert.Null(result.Error);
            Assert.Null(result.HistoryWarning);
            Assert.Equal(destination, result.TrimPath);
            Assert.Null(result.SharePath);
            Assert.False(File.Exists(SavedOutput.HistoryPath(first.File.DirectoryName!)));
            Assert.Equal(oldLine, File.ReadAllText(oldHistory));
            if (!enabled)
            {
                Assert.False(File.Exists(SavedOutput.HistoryPath(user.Path)));
                return;
            }

            var entries = SavedOutput.Read(user.Path);
            Assert.Equal(2, entries.Length);
            Assert.Equal(new SavedOutput(clip.ClipPath, range.Start, range.Stop, saved.TrimPath, "trim"), entries[0]);
            Assert.Equal(new SavedOutput(copy, range.Start, range.Stop, destination, "trim"), entries[1]);
            var after = DateTime.UtcNow;
            foreach (var line in File.ReadLines(SavedOutput.HistoryPath(user.Path)))
            {
                using var record = JsonDocument.Parse(line);
                var time = record.RootElement.GetProperty("SavedAtUtc").GetDateTime();
                Assert.Equal(DateTimeKind.Utc, time.Kind);
                Assert.InRange(time, before, after);
            }
        }
        finally
        {
            GlobalFFOptions.Configure(previous);
        }
    }

    [Fact]
    public async Task IncompatibleAudioStopsBothOutputsAndLeavesTheEarlierCopyAlone()
    {
        using var clip = new TestClipFixture(FFmpegPath, extension: ".mkv", audioCodec: "wmav2");
        var source = VideoFile.FromFile(new FileInfo(clip.ClipPath));
        Assert.NotNull(source);
        using var folder = new TestSettingsFolder();
        var trim = Path.Combine(folder.Path, "test.mkv");
        var existing = Path.ChangeExtension(trim, ".share.mp4");
        const string previousCopy = "Existing copy";
        File.WriteAllText(existing, previousCopy);
        using var user = new TestSettingsFolder();
        var preferences = new AdvancedSavePreferences(_settings, new SettingsFile(user.Path));
        Assert.True(preferences.TrySetHistoryEnabled(true));
        var settings = preferences.Settings with
        {
            Video = _settings.VideoSettings.WithEncoder(VideoEncoder.X264, _settings.VideoPresets) with { Reencode = true, Preset = "ultrafast" },
            Naming = _settings.NamingSettings with { ShareTemplate = "test.share" },
            Audio = new AudioSelection(AudioMode.Copy, []),
            Share = new ShareSettings(SeparateFile: true),
        };
        using var encoders = new EncoderCheck(TestPaths.FFmpegDirectory, [settings.Video.Encoder.Name]);
        using var log = new OperationLog(settingsDirectory: null);
        var export = new ClipExport(source, settings, false, encoders, log);
        var previous = GlobalFFOptions.Current;
        GlobalFFOptions.Configure(new FFOptions { BinaryFolder = TestPaths.FFmpegDirectory });
        try
        {
            var range = new EncodingRange(TimeSpan.Zero, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(10));
            var streams = new ClipStreams([0], [1], [], []);
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => export.PreviewAsync(range, streams, null));
            var result = await RunSafety.WaitForSaveAsync(
                export.SaveAsync(range, streams, null, new PickedFile(trim), progress: null)
            );
            Assert.Equal(error.Message, result.Error);
            Assert.Contains("Mix", result.Error);
            Assert.Null(result.TrimPath);
            Assert.Null(result.SharePath);
            Assert.Contains("wmav2", result.Error, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            GlobalFFOptions.Configure(previous);
        }

        Assert.Equal(previousCopy, File.ReadAllText(existing));
        Assert.False(File.Exists(SavedOutput.HistoryPath(user.Path)));
        Assert.Equal(existing, Assert.Single(Directory.GetFiles(folder.Path)));
    }

    [Fact]
    public async Task ReadingTheBitrateDoesNotPostToTheEditorsContext()
    {
        using var clip = new TestClipFixture(twoAudioTracks: false);
        var source = VideoFile.FromFile(new FileInfo(clip.ClipPath));
        Assert.NotNull(source);
        var previous = GlobalFFOptions.Current;
        GlobalFFOptions.Configure(new FFOptions { BinaryFolder = TestPaths.FFmpegDirectory });
        try
        {
            var context = new ClosedSynchronizationContext();
            var current = SynchronizationContext.Current;
            Task<RecordingOutputs> read;
            try
            {
                SynchronizationContext.SetSynchronizationContext(context);
                read = source.ReadOutputsAsync();
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(current);
            }

            Assert.True((await read).VideoBitrate > 0);
            Assert.Equal(0, context.Posts);
        }
        finally
        {
            GlobalFFOptions.Configure(previous);
        }
    }

    [Fact]
    public async Task CustomVideoValuesReachPreviewAndTheSavedFile()
    {
        const string height = "900";
        const string rate = "48";
        const string bitrate = "1045";
        using var clip = new TestClipFixture(twoAudioTracks: false);
        var source = VideoFile.FromFile(new FileInfo(clip.ClipPath));
        Assert.NotNull(source);
        using var folder = new TestSettingsFolder();
        var file = new SettingsFile(folder.Path);
        var preferences = new AdvancedSavePreferences(_settings, file);
        var draft = preferences.CreateDraft();
        var profile = new VideoSettings(true, VideoEncoder.X264) { Preset = "ultrafast" };
        draft.SetVideo(profile.WithValues(height, rate, bitrate));
        draft.SetShare(new ShareSettings(SeparateFile: false));
        draft.SetOutputFolder(SaveFolder.FromPath(folder.Path));
        using var encoders = new EncoderCheck(TestPaths.FFmpegDirectory, [profile.Encoder.Name]);
        using var log = new OperationLog(settingsDirectory: null);
        var range = new EncodingRange(TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(10));
        var streams = new ClipStreams([0], [1], [], []);
        var previous = GlobalFFOptions.Current;
        GlobalFFOptions.Configure(new FFOptions { BinaryFolder = TestPaths.FFmpegDirectory });
        try
        {
            var preview = await new ClipExport(source, draft.Settings, false, encoders, log).PreviewAsync(range, streams, null);
            Assert.Contains($"fps={rate},scale=-2:{height}", preview.Commands);
            Assert.Contains($"-b:v {bitrate}k", preview.Commands);

            Assert.True(preferences.TrySaveAsDefault(draft));
            var restarted = new AdvancedSavePreferences(file.LoadAsUser(), file);
            Assert.Equal(draft.Settings.Video, restarted.Settings.Video);
            var export = new ClipExport(source, restarted.Settings, false, encoders, log);
            var saved = await RunSafety.WaitForSaveAsync(
                export.SaveAsync(range, streams, null, null, progress: null)
            );
            Assert.Null(saved.Error);
            Assert.NotNull(saved.SharePath);
            using var output = Probe(saved.SharePath);
            var tracks = output.RootElement.GetProperty("streams").EnumerateArray();
            var video = Assert.Single(tracks, stream => stream.GetProperty("codec_type").GetString() == "video");
            Assert.Equal(1600, video.GetProperty("width").GetInt32());
            Assert.Equal(height, video.GetProperty("height").ToString());
            Assert.Equal($"{rate}/1", video.GetProperty("avg_frame_rate").GetString());
        }
        finally
        {
            GlobalFFOptions.Configure(previous);
        }
    }

    [Fact]
    public async Task PreviewUsesTheOriginalMarksAndBitrateWithoutCreatingEitherFile()
    {
        using var clip = new TestClipFixture(twoAudioTracks: true);
        var source = VideoFile.FromFile(new FileInfo(clip.ClipPath));
        Assert.NotNull(source);
        using var folder = new TestSettingsFolder();
        using var user = new TestSettingsFolder();
        var preferences = new AdvancedSavePreferences(_settings, new SettingsFile(user.Path));
        Assert.True(preferences.TrySetHistoryEnabled(true));
        var settings = preferences.Settings with
        {
            Video = _settings.VideoSettings.WithEncoder(VideoEncoder.X264, _settings.VideoPresets) with { Reencode = true, Preset = "ultrafast", BitrateKbps = 2500 },
            Share = new ShareSettings(SeparateFile: true),
            OutputFolder = SaveFolder.FromPath(folder.Path),
        };
        using var encoders = new EncoderCheck(TestPaths.FFmpegDirectory, [settings.Video.Encoder.Name]);
        using var log = new OperationLog(settingsDirectory: null);
        var export = new ClipExport(source, settings, false, encoders, log);
        var range = new EncodingRange(TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(7), TimeSpan.FromSeconds(10));
        var streams = new ClipStreams([0], [1, 2], [], []);
        var previous = GlobalFFOptions.Current;
        GlobalFFOptions.Configure(new FFOptions { BinaryFolder = TestPaths.FFmpegDirectory });
        try
        {
            var preview = await export.PreviewAsync(range, streams, null);
            Assert.True(preview.UsedCreationTime);
            Assert.NotNull(preview.TrimPath);
            Assert.Equal(Path.Combine(folder.Path, "Trimmed " + clip.FileName), preview.TrimPath);
            Assert.Equal((long)Math.Round(source.File.Length / 2.0), preview.TrimBytes);
            Assert.InRange(preview.ShareBytes!.Value, 1_600_000, 1_800_000);
            var commands = preview.Commands.Split(Environment.NewLine);
            Assert.Equal(2, commands.Length);
            Assert.All(commands, command =>
            {
                Assert.Contains(clip.ClipPath, command);
                Assert.Contains("-ss", command);
                Assert.Contains("-to", command);
                Assert.Contains(folder.Path, command);
            });
            Assert.DoesNotContain(preview.TrimPath, preview.Commands);
            Assert.Contains("libx264", preview.Commands);
            Assert.Contains("2500k", preview.Commands);
            var useSource = settings with { Video = settings.Video with { BitrateKbps = null }, OutputExtension = VideoExtension.Mkv };
            Assert.True((await source.ReadOutputsAsync()).VideoBitrate > 0);
            var measured = await new ClipExport(source, useSource, false, encoders, log).PreviewAsync(range, streams, null);
            Assert.NotNull(measured.TrimBytes);
            Assert.NotNull(measured.ShareBytes);
            Assert.Contains("libx264", measured.Commands);

            using var mkv = new TestClipFixture(twoAudioTracks: true, extension: ".mkv");
            var unmeasured = VideoFile.FromFile(new FileInfo(mkv.ClipPath));
            Assert.NotNull(unmeasured);
            var missing = await unmeasured.ReadOutputsAsync();
            Assert.False(missing.VideoBitrate > 0);
            Assert.Null(missing.EstimateMainFile(useSource, range));
            var unknown = await new ClipExport(unmeasured, useSource, false, encoders, log).PreviewAsync(range, streams, null);
            Assert.NotNull(unknown.TrimBytes);
            Assert.Null(unknown.ShareBytes);
            Assert.DoesNotContain("libx264", unknown.Commands);
            Assert.Contains("bitrate", unknown.Warning, StringComparison.OrdinalIgnoreCase);
            Assert.Empty(Directory.GetFiles(folder.Path));
            Assert.False(File.Exists(SavedOutput.HistoryPath(user.Path)));

            var progress = new ExportLog();
            var saved = await RunSafety.WaitForSaveAsync(
                export.SaveAsync(range, streams, null, null, progress)
            );
            Assert.Null(saved.Error);
            Assert.Contains(progress, item => item.Stage == ExportStage.Trimming && item.FileName == Path.GetFileName(saved.TrimPath));
            Assert.Contains(progress, item => item.Stage == ExportStage.Encoding && item.Percent == null &&
                item.FileName == Path.GetFileName(saved.SharePath) && item.SavedTrim == Path.GetFileName(saved.TrimPath));
            Assert.Equal(preview.TrimPath, saved.TrimPath);
            Assert.Equal(preview.SharePath, saved.SharePath);
            Assert.True(File.Exists(saved.SharePath));
            Assert.NotNull(saved.TrimPath);
            Assert.NotNull(saved.SharePath);
            var trim = new SavedOutput(clip.ClipPath, range.Start, range.Stop, saved.TrimPath, "trim");
            var share = new SavedOutput(clip.ClipPath, range.Start, range.Stop, saved.SharePath, "share");
            Assert.Equal(new[] { trim, share }, SavedOutput.Read(user.Path));
            Assert.False(File.Exists(SavedOutput.HistoryPath(folder.Path)));
        }
        finally
        {
            GlobalFFOptions.Configure(previous);
        }
    }

    [Theory]
    [InlineData(HistoryProblem.Locked)]
    [InlineData(HistoryProblem.ReadOnly)]
    [InlineData(HistoryProblem.Incomplete)]
    [InlineData(HistoryProblem.OtherFile)]
    [InlineData(HistoryProblem.OldFormat)]
    public async Task RepeatedSavesKeepEarlierMarksAndSurviveAHistoryFailure(HistoryProblem problem)
    {
        using var clip = new TestClipFixture(twoAudioTracks: false, extension: ".mkv");
        var source = VideoFile.FromFile(new FileInfo(clip.ClipPath));
        Assert.NotNull(source);
        using var folder = new TestSettingsFolder();
        using var user = new TestSettingsFolder();
        var preferences = new AdvancedSavePreferences(_settings, new SettingsFile(user.Path));
        Assert.True(preferences.TrySetHistoryEnabled(true));
        var settings = preferences.Settings with
        {
            OutputFolder = SaveFolder.FromPath(folder.Path),
        };
        // A stream copy must work even when no encoder is available.
        using var encoders = new EncoderCheck(TestPaths.FFmpegDirectory, []);
        Assert.Empty(await encoders.Current);
        var range = new EncodingRange(TimeSpan.FromSeconds(1.25), TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(10));
        var streams = new ClipStreams([0], [1], [], []);
        var previous = GlobalFFOptions.Current;
        GlobalFFOptions.Configure(new FFOptions { BinaryFolder = TestPaths.FFmpegDirectory });
        try
        {
            using var log = new OperationLog(settingsDirectory: null);
            var export = new ClipExport(source, settings, false, encoders, log);
            var first = await RunSafety.WaitForSaveAsync(
                export.SaveAsync(range, streams, null, null, progress: null)
            );
            Assert.Null(first.Error);
            Assert.Null(first.HistoryWarning);
            var history = SavedOutput.HistoryPath(user.Path);
            var original = File.ReadAllBytes(history);
            if (problem == HistoryProblem.Incomplete)
            {
                File.WriteAllBytes(history, original[..^2]);
            }
            else if (problem == HistoryProblem.OtherFile)
            {
                File.WriteAllText(history, "This file belongs to another application.\n");
            }
            else if (problem == HistoryProblem.OldFormat)
            {
                File.WriteAllText(history, "{\"ClipChopper\":1,\"Source\":\"old.mkv\",\"Output\":\"trim.mkv\"}\n");
            }

            var before = File.ReadAllBytes(history);
            var info = new FileInfo(history);
            try
            {
                info.IsReadOnly = problem == HistoryProblem.ReadOnly;
                using var fileLock = problem == HistoryProblem.Locked
                    ? File.Open(history, FileMode.Open, FileAccess.Read, FileShare.None)
                    : null;
                var blocked = await RunSafety.WaitForSaveAsync(
                    export.SaveAsync(range, streams, null, null, progress: null)
                );
                Assert.Null(blocked.Error);
                Assert.NotNull(blocked.HistoryWarning);
                Assert.True(File.Exists(blocked.TrimPath));
            }
            finally
            {
                if (problem == HistoryProblem.ReadOnly && File.Exists(history))
                {
                    info.IsReadOnly = false;
                }
            }

            Assert.Equal(before, File.ReadAllBytes(history));
            if (problem is HistoryProblem.Incomplete or HistoryProblem.OtherFile or HistoryProblem.OldFormat)
            {
                File.WriteAllBytes(history, original);
            }

            var later = range with { Start = TimeSpan.FromSeconds(2), Stop = TimeSpan.FromSeconds(7.5) };
            var last = await RunSafety.WaitForSaveAsync(
                export.SaveAsync(later, streams, null, null, progress: null)
            );
            Assert.Null(last.Error);
            Assert.Null(last.HistoryWarning);
            Assert.NotEqual(first.TrimPath, last.TrimPath);
            var entries = SavedOutput.Read(user.Path);
            Assert.Equal(2, entries.Length);
            Assert.Equal(first.TrimPath, entries[0].Output);
            Assert.Equal(range.Start, entries[0].Start);
            Assert.Equal(last.TrimPath, entries[1].Output);
            Assert.Equal(later.Stop, entries[1].End);
        }
        finally
        {
            GlobalFFOptions.Configure(previous);
        }
    }

    private async Task CutAndEncodeAsync(VideoSettings profile)
    {
        using var encoders = new EncoderCheck(TestPaths.FFmpegDirectory, [profile.Encoder.Name]);
        var available = await RunSafety.WaitForEncodersAsync(encoders);
        Assert.Contains(profile.Encoder.Name, available);
        using var clip = new TestClipFixture(twoAudioTracks: true);
        var source = clip.ClipPath;
        var trim = Path.ChangeExtension(source, ".cut.mp4");
        File.WriteAllText(trim, "Replace this earlier export.");
        var share = Path.Combine(Path.GetDirectoryName(trim)!, $"Converted_{File.GetCreationTime(source):HHmm_dd_MM_yyyy}.mp4");
        var start = TimeSpan.FromMilliseconds(StartMs);
        var stop = TimeSpan.FromMilliseconds(EndMs);
        var videoFile = VideoFile.FromFile(new FileInfo(source));
        Assert.NotNull(videoFile);
        var preferences = new AdvancedSavePreferences(_settings, new SettingsFile(null));
        using var log = new OperationLog(settingsDirectory: null);
        var export = new ClipExport(videoFile, preferences.Settings with { Video = profile }, false, encoders, log);
        var previous = GlobalFFOptions.Current;
        GlobalFFOptions.Configure(new FFOptions { BinaryFolder = TestPaths.FFmpegDirectory });
        try
        {
            var save = export.SaveAsync(
                new EncodingRange(start, stop, TimeSpan.FromSeconds(10)),
                new ClipStreams([0], [1, 2], [], []),
                crop: null,
                pickedFile: new PickedFile(trim),
                progress: null
            );
            var result = await RunSafety.WaitForSaveAsync(save);
            Assert.Null(result.UnavailableEncoder);
            Assert.Null(result.Error);
            Assert.Equal(trim, result.TrimPath);
            Assert.Equal(share, result.SharePath);
        }
        finally
        {
            GlobalFFOptions.Configure(previous);
        }

        using var cut = Probe(trim);
        var streams = cut.RootElement.GetProperty("streams").EnumerateArray();
        var original = Assert.Single(streams, stream => stream.GetProperty("codec_type").GetString() == "video");
        Assert.Equal("h264", original.GetProperty("codec_name").GetString());
        var tracks = streams.Where(stream => stream.GetProperty("codec_type").GetString() == "audio").ToArray();
        Assert.Equal(2, tracks.Length);
        Assert.All(tracks, track => Assert.Equal("aac", track.GetProperty("codec_name").GetString()));
        AssertMarkedDuration(original, 3 * MainWindowPage.FrameToleranceMs);
        Assert.Equal(FirstVideoPacketHash(source, StartMs), FirstVideoPacketHash(trim, 0));

        using var copy = Probe(share);
        var compressed = copy.RootElement.GetProperty("streams").EnumerateArray();
        var video = Assert.Single(compressed, stream => stream.GetProperty("codec_type").GetString() == "video");
        Assert.Equal("hevc", video.GetProperty("codec_name").GetString());
        Assert.Equal("hvc1", video.GetProperty("codec_tag_string").GetString());
        var encoder = video.GetProperty("tags").GetProperty("encoder").GetString();
        Assert.EndsWith($" {profile.Encoder.Name}", encoder);
        AssertMarkedDuration(video, MainWindowPage.FrameToleranceMs);
        var mix = Assert.Single(compressed, stream => stream.GetProperty("codec_type").GetString() == "audio");
        Assert.Equal("aac", mix.GetProperty("codec_name").GetString());
        AssertAudioTones(share, includeFirstTrack: true);
    }
}
