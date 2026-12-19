using ClipChopper.Configuration;
using ClipChopper.Domain;
using ClipChopper.Editing;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using FFMpegCore;
using Xunit;
using static ClipChopper.WinUIApp.UiTests.Infrastructure.ClipProbe;
using static ClipChopper.WinUIApp.UiTests.Infrastructure.TestClipFixture;

namespace ClipChopper.WinUIApp.UiTests.Tests;

public sealed class SaveIntegrationTests
{
    private readonly AppSettings _settings;

    public SaveIntegrationTests()
    {
        _settings = new SettingsFile(null).Load(elevated: false);
    }

    [HardwareFact]
    [Trait("Hardware", "NVENC")]
    public Task DefaultProfileCutsAndMixesTwoTracksIntoAnHevcShare()
    {
        RunSafety.ThrowIfStopped();
        return CutAndEncodeAsync(_settings.VideoSettings);
    }

    [Fact]
    public Task SoftwareEncoderCutsAndMixesTwoTracksIntoAnHevcShare()
    {
        var software = _settings.VideoSettings with { Encoder = "libx265", Preset = "ultrafast" };
        return CutAndEncodeAsync(software);
    }

    [Fact]
    public async Task ShareFailureReturnsThePublishedTrimAndLeavesTheEarlierCopyAlone()
    {
        using var clip = new TestClipFixture(FFmpegPath, twoAudioTracks: false, extension: ".mkv", audioCodec: "wmav2", cameraData: false);
        var source = VideoFile.FromFile(new FileInfo(clip.ClipPath));
        Assert.NotNull(source);
        using var folder = new TestSettingsFolder();
        var trim = Path.Combine(folder.Path, "test.mkv");
        var existing = Path.ChangeExtension(trim, ".share.mp4");
        const string previousCopy = "Existing copy";
        File.WriteAllText(existing, previousCopy);
        var preferences = new AdvancedSavePreferences(_settings, new SettingsFile(null));
        var settings = preferences.Settings with
        {
            Video = _settings.VideoSettings with { Reencode = true, Encoder = "libx264", Preset = "ultrafast" },
            Naming = _settings.NamingSettings with { ShareTemplate = "test.share" },
            Audio = new AudioSelection(AudioMode.Copy, []),
            Share = new ShareSettings(SeparateFile: true, UseTrimmedFile: false),
        };
        using var encoders = new EncoderCheck(TestPaths.FFmpegDirectory, [settings.Video.Encoder]);
        var export = new ClipExport(source, settings, false, encoders);
        var previous = GlobalFFOptions.Current;
        GlobalFFOptions.Configure(new FFOptions { BinaryFolder = TestPaths.FFmpegDirectory });
        try
        {
            var save = export.SaveAsync(
                new EncodingRange(TimeSpan.FromMilliseconds(StartMs), TimeSpan.FromMilliseconds(EndMs), TimeSpan.FromSeconds(10)),
                new ClipStreams([0], [1], [], []),
                crop: null,
                pickedFile: new PickedFile(trim),
                progress: null
            );
            var result = await RunSafety.WaitForSaveAsync(save);
            Assert.Equal(trim, result.TrimPath);
            Assert.Null(result.SharePath);
            Assert.Contains("wmav2", result.Error, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            GlobalFFOptions.Configure(previous);
        }

        Assert.Equal(previousCopy, File.ReadAllText(existing));
        var entry = Assert.Single(SavedOutput.Read(folder.Path));
        Assert.Equal(Path.GetRelativePath(folder.Path, clip.ClipPath), entry.Source);
        Assert.Equal(Path.GetFileName(trim), entry.Output);
        Assert.Equal("trim", entry.Kind);
        Assert.Equal(trim, Assert.Single(Directory.GetFiles(folder.Path).Except([existing, SavedOutput.HistoryPath(folder.Path)])));
        using var output = Probe(trim);
        Assert.Contains(output.RootElement.GetProperty("streams").EnumerateArray(),
            stream => stream.GetProperty("codec_name").GetString() == "wmav2");
    }

    [Fact]
    public async Task PreviewDescribesTheFutureTrimWithoutCreatingIt()
    {
        using var clip = new TestClipFixture(twoAudioTracks: true);
        var source = VideoFile.FromFile(new FileInfo(clip.ClipPath));
        Assert.NotNull(source);
        using var folder = new TestSettingsFolder();
        var preferences = new AdvancedSavePreferences(_settings, new SettingsFile(null));
        var settings = preferences.Settings with
        {
            Video = _settings.VideoSettings with { Reencode = true, Encoder = "libx264", Preset = "ultrafast", BitrateKbps = 2500 },
            Share = new ShareSettings(SeparateFile: true, UseTrimmedFile: true),
            OutputFolder = folder.Path,
        };
        using var encoders = new EncoderCheck(TestPaths.FFmpegDirectory, [settings.Video.Encoder]);
        var export = new ClipExport(source, settings, false, encoders);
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
            Assert.Contains(clip.ClipPath, commands[0]);
            Assert.Contains("-ss", commands[0]);
            Assert.Contains("-to", commands[0]);
            Assert.Contains(folder.Path, commands[0]);
            Assert.DoesNotContain(preview.TrimPath, commands[0]);
            Assert.Contains(preview.TrimPath, preview.Commands);
            Assert.Contains("libx264", preview.Commands);
            Assert.Contains("2500k", preview.Commands);
            var useSource = settings with { Video = settings.Video with { BitrateKbps = null }, OutputExtension = VideoExtension.Mkv };
            var unknown = await new ClipExport(source, useSource, false, encoders).PreviewAsync(range, streams, null);
            Assert.NotNull(unknown.TrimBytes);
            Assert.Null(unknown.ShareBytes);
            Assert.DoesNotContain("libx264", unknown.Commands);
            Assert.Contains("bitrate", unknown.Warning, StringComparison.OrdinalIgnoreCase);
            Assert.Empty(Directory.GetFiles(folder.Path));

            var progress = new ExportLog();
            var saved = await RunSafety.WaitForSaveAsync(export.SaveAsync(range, streams, null, null, progress));
            Assert.Null(saved.Error);
            Assert.Contains(new ExportProgress(ExportStage.Encoding, null), progress);
            Assert.Equal(preview.TrimPath, saved.TrimPath);
            Assert.Equal(preview.SharePath, saved.SharePath);
            Assert.True(File.Exists(saved.SharePath));
            var original = Path.GetRelativePath(folder.Path, clip.ClipPath);
            Assert.NotNull(saved.TrimPath);
            Assert.NotNull(saved.SharePath);
            var trim = new SavedOutput(original, range.Start, range.Stop, Path.GetFileName(saved.TrimPath), "trim");
            var share = new SavedOutput(original, range.Start, range.Stop, Path.GetFileName(saved.SharePath), "share");
            Assert.Equal(new[] { trim, share }, SavedOutput.Read(folder.Path));
        }
        finally
        {
            GlobalFFOptions.Configure(previous);
        }
    }

    private sealed class ExportLog : System.Collections.Concurrent.ConcurrentQueue<ExportProgress>, IProgress<ExportProgress>
    {
        public void Report(ExportProgress value) => Enqueue(value);
    }

    public enum HistoryProblem { Locked, ReadOnly, Incomplete, OtherFile }

    [Theory]
    [InlineData(HistoryProblem.Locked)]
    [InlineData(HistoryProblem.ReadOnly)]
    [InlineData(HistoryProblem.Incomplete)]
    [InlineData(HistoryProblem.OtherFile)]
    public async Task RepeatedSavesKeepEarlierMarksAndSurviveAHistoryFailure(HistoryProblem problem)
    {
        using var clip = new TestClipFixture(twoAudioTracks: false, extension: ".mkv");
        var source = VideoFile.FromFile(new FileInfo(clip.ClipPath));
        Assert.NotNull(source);
        using var folder = new TestSettingsFolder();
        var preferences = new AdvancedSavePreferences(_settings, new SettingsFile(null));
        var settings = preferences.Settings with
        {
            Video = _settings.VideoSettings with { Reencode = false },
            OutputFolder = folder.Path,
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
            var export = new ClipExport(source, settings, false, encoders);
            var first = await RunSafety.WaitForSaveAsync(export.SaveAsync(range, streams, null, null, progress: null));
            Assert.Null(first.Error);
            Assert.Null(first.HistoryWarning);
            var history = SavedOutput.HistoryPath(folder.Path);
            var original = File.ReadAllBytes(history);
            if (problem == HistoryProblem.Incomplete)
            {
                File.WriteAllBytes(history, original[..^2]);
            }
            else if (problem == HistoryProblem.OtherFile)
            {
                File.WriteAllText(history, "This file belongs to another application.\n");
            }

            var before = File.ReadAllBytes(history);
            var info = new FileInfo(history);
            try
            {
                info.IsReadOnly = problem == HistoryProblem.ReadOnly;
                using var fileLock = problem == HistoryProblem.Locked
                    ? File.Open(history, FileMode.Open, FileAccess.Read, FileShare.None)
                    : null;
                var blocked = await RunSafety.WaitForSaveAsync(export.SaveAsync(range, streams, null, null, progress: null));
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
            if (problem is HistoryProblem.Incomplete or HistoryProblem.OtherFile)
            {
                File.WriteAllBytes(history, original);
            }

            var later = range with { Start = TimeSpan.FromSeconds(2), Stop = TimeSpan.FromSeconds(7.5) };
            var last = await RunSafety.WaitForSaveAsync(export.SaveAsync(later, streams, null, null, progress: null));
            Assert.Null(last.Error);
            Assert.Null(last.HistoryWarning);
            Assert.NotEqual(first.TrimPath, last.TrimPath);
            var entries = SavedOutput.Read(folder.Path);
            Assert.Equal(2, entries.Length);
            Assert.Equal(Path.GetFileName(first.TrimPath), entries[0].Output);
            Assert.Equal(range.Start, entries[0].Start);
            Assert.Equal(Path.GetFileName(last.TrimPath), entries[1].Output);
            Assert.Equal(later.Stop, entries[1].End);
        }
        finally
        {
            GlobalFFOptions.Configure(previous);
        }
    }

    private async Task CutAndEncodeAsync(VideoSettings profile)
    {
        using var encoders = new EncoderCheck(TestPaths.FFmpegDirectory, [profile.Encoder]);
        var available = await RunSafety.WaitForEncodersAsync(encoders);
        Assert.Contains(profile.Encoder, available);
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
        var export = new ClipExport(videoFile, preferences.Settings with { Video = profile }, false, encoders);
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
        AssertMarkedDuration(original, 3 * MainWindowPage.FrameToleranceMs, StartMs);
        Assert.Equal(FirstVideoPacketHash(source, StartMs), FirstVideoPacketHash(trim, 0));

        using var copy = Probe(share);
        var compressed = copy.RootElement.GetProperty("streams").EnumerateArray();
        var video = Assert.Single(compressed, stream => stream.GetProperty("codec_type").GetString() == "video");
        Assert.Equal("hevc", video.GetProperty("codec_name").GetString());
        Assert.Equal("hvc1", video.GetProperty("codec_tag_string").GetString());
        var encoder = video.GetProperty("tags").GetProperty("encoder").GetString();
        Assert.EndsWith($" {profile.Encoder}", encoder);
        AssertMarkedDuration(video, MainWindowPage.FrameToleranceMs, StartMs);
        var mix = Assert.Single(compressed, stream => stream.GetProperty("codec_type").GetString() == "audio");
        Assert.Equal("aac", mix.GetProperty("codec_name").GetString());
        AssertAudioTones(share, includeFirstTrack: true);
    }
}
