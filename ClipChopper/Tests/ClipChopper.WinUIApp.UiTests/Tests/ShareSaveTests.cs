using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using ClipChopper.Configuration;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using FlaUI.Core.Tools;
using Xunit;
using static ClipChopper.WinUIApp.UiTests.Infrastructure.TestClipFixture;

namespace ClipChopper.WinUIApp.UiTests.Tests;

[Collection("UI")]
public sealed class ShareSaveTests
{
    private readonly TestClipFixture _clip;

    public ShareSaveTests(TestClipFixture clip)
    {
        _clip = clip;
    }

    [UiFact]
    public void SaveKeepsTheTrimAndMixesTheMarkedRangeInAShareCopy()
    {
        using var settings = new TestSettingsFolder();
        using var clip = new TestClipFixture(twoAudioTracks: true);
        const int height = 480;
        var profile = new { VideoSettings = new { Reencode = true, Encoder = "libx264", Preset = "ultrafast", Height = height } };
        File.WriteAllText(settings.FilePath, JsonSerializer.Serialize(profile));
        using var app = clip.OpenInAppWithSettings(settings.Path);
        app.Page.MarkRange(StartMs, EndMs);
        const string previousCopy = "Keep this file";
        var existing = Path.Combine(settings.Path, "my clip.share.mp4");
        File.WriteAllText(existing, previousCopy);

        var trim = Save(app, settings);
        Assert.Equal(previousCopy, File.ReadAllText(existing));
        using var trimmed = Probe(trim);
        var streams = trimmed.RootElement.GetProperty("streams").EnumerateArray();
        Assert.Equal(2, streams.Count(stream => stream.GetProperty("codec_type").GetString() == "audio"));
        var trimVideo = Assert.Single(streams, stream => stream.GetProperty("codec_type").GetString() == "video");

        // Stream copy can include two reordered frames past the end mark.
        AssertMarkedDuration(trimVideo, 3 * MainWindowPage.FrameToleranceMs);

        var copyPath = Path.ChangeExtension(trim, ".share_1.mp4");
        using var share = Probe(copyPath);
        var compressed = share.RootElement.GetProperty("streams").EnumerateArray();
        var audio = Assert.Single(compressed, stream => stream.GetProperty("codec_type").GetString() == "audio");
        Assert.Equal("aac", audio.GetProperty("codec_name").GetString());
        AssertAudioTones(copyPath, includeFirstTrack: true);
        var video = Assert.Single(compressed, stream => stream.GetProperty("codec_type").GetString() == "video");
        Assert.Equal("h264", video.GetProperty("codec_name").GetString());
        Assert.Equal(height, video.GetProperty("height").GetInt32());
        Assert.NotEqual(height, trimVideo.GetProperty("height").GetInt32());
        Assert.Equal(trimVideo.GetProperty("avg_frame_rate").GetString(), video.GetProperty("avg_frame_rate").GetString());
        AssertMarkedDuration(video, MainWindowPage.FrameToleranceMs);
    }

    [UiFact]
    public void HevcShareKeepsOnlyTheSelectedToneAndTrimRetainsBothTracks()
    {
        using var settings = new TestSettingsFolder();
        using var clip = new TestClipFixture(twoAudioTracks: true);
        File.WriteAllText(settings.FilePath, """{"VideoSettings":{"Reencode":true,"Encoder":"libx265","Preset":"ultrafast"}}""");
        using var app = clip.OpenInAppWithSettings(settings.Path);
        var advanced = app.OpenAdvancedSave();
        advanced.SelectTab("Audio");
        advanced.SelectOption("Keep only selected tracks...");
        advanced.SelectTrack(index: 1, count: 2);
        advanced.Close();

        var trim = Save(app, settings);
        using var original = Probe(trim);
        var streams = original.RootElement.GetProperty("streams").EnumerateArray();
        Assert.Equal(2, streams.Count(stream => stream.GetProperty("codec_type").GetString() == "audio"));

        var copyPath = Path.ChangeExtension(trim, ".share.mp4");
        using var share = Probe(copyPath);
        var compressed = share.RootElement.GetProperty("streams").EnumerateArray();
        Assert.Single(compressed, stream => stream.GetProperty("codec_type").GetString() == "audio");
        AssertAudioTones(copyPath, includeFirstTrack: false);
        var video = Assert.Single(compressed, stream => stream.GetProperty("codec_type").GetString() == "video");
        Assert.Equal("hevc", video.GetProperty("codec_name").GetString());
        Assert.Equal("hvc1", video.GetProperty("codec_tag_string").GetString());
    }

    [UiFact]
    public void RestartKeepsSelectedModeWithoutSharingAnEarlierTrack()
    {
        using var settings = new TestSettingsFolder();
        WriteCpuProfile(settings);
        const string selected = "Keep only selected tracks...";
        using (var app = _clip.OpenInAppWithSettings(settings.Path))
        {
            var advanced = app.OpenAdvancedSave();
            advanced.SelectTab("Audio");
            advanced.SelectOption(selected);
            advanced.SelectTrack(index: 0, count: 1);
            Assert.True(app.CloseMainWindow());
        }

        using var restarted = _clip.OpenInAppWithSettings(settings.Path);
        var restored = restarted.OpenAdvancedSave();
        restored.SelectTab("Audio");
        Assert.True(restored.IsOptionSelected(selected));
        Assert.Equal([false], restored.SelectedTracks(1));
        restored.Close();

        var trim = Save(restarted, settings);
        using var share = Probe(Path.ChangeExtension(trim, ".share.mp4"));
        var streams = share.RootElement.GetProperty("streams").EnumerateArray();
        Assert.DoesNotContain(streams, stream => stream.GetProperty("codec_type").GetString() == "audio");
    }

    [UiFact]
    public void KeepAudioAsIsWritesBothTracksToTheShareCopy()
    {
        using var settings = new TestSettingsFolder();
        using var clip = new TestClipFixture(twoAudioTracks: true);
        WriteCpuProfile(settings);
        using var app = clip.OpenInAppWithSettings(settings.Path);
        var advanced = app.OpenAdvancedSave();
        advanced.SelectTab("Audio");
        advanced.SelectOption("Keep as is");
        advanced.Close();

        var trim = Save(app, settings);
        using var share = Probe(Path.ChangeExtension(trim, ".share.mp4"));
        var streams = share.RootElement.GetProperty("streams").EnumerateArray();
        Assert.Equal(2, streams.Count(stream => stream.GetProperty("codec_type").GetString() == "audio"));
    }

    [UiFact]
    public void SingleTrackMkvProducesOneAacTrackInTheShareCopy()
    {
        using var settings = new TestSettingsFolder();
        using var clip = new TestClipFixture(twoAudioTracks: false, extension: ".mkv");
        WriteCpuProfile(settings);
        using var app = clip.OpenInAppWithSettings(settings.Path);
        var trim = Save(app, settings, "clip.mkv");
        using var share = Probe(Path.ChangeExtension(trim, ".share.mp4"));
        var streams = share.RootElement.GetProperty("streams").EnumerateArray();
        var audio = Assert.Single(streams, stream => stream.GetProperty("codec_type").GetString() == "audio");
        Assert.Equal("aac", audio.GetProperty("codec_name").GetString());
    }

    [UiFact]
    public void KeepAsIsWritesOnlyTheTrim()
    {
        using var settings = new TestSettingsFolder();
        File.WriteAllText(settings.FilePath, """{"VideoSettings":{"Reencode":false}}""");
        using var app = _clip.OpenInAppWithSettings(settings.Path);

        var trim = Save(app, settings);
        Assert.Equal(trim, Assert.Single(Directory.GetFiles(settings.Path, "*.mp4")));
    }

    private static void WriteCpuProfile(TestSettingsFolder settings)
    {
        File.WriteAllText(settings.FilePath, """{"VideoSettings":{"Reencode":true,"Encoder":"libx264","Preset":"ultrafast"}}""");
    }

    private static string Save(ClipChopperApp app, TestSettingsFolder settings, string fileName = "my clip.mp4")
    {
        var trim = Path.Combine(settings.Path, fileName);
        app.OpenPicker(PickerButton.SaveClip).SaveAs(trim);
        Retry.WhileFalse(
            () => File.Exists(trim) && new FileInfo(trim).Length > 0 && app.Page.SaveButton.IsEnabled,
            TimeSpan.FromSeconds(30),
            UiTiming.PollInterval,
            throwOnTimeout: true
        );
        return trim;
    }

    private static void AssertMarkedDuration(JsonElement video, int toleranceMs)
    {
        var duration = TimeSpan.FromSeconds(double.Parse(video.GetProperty("duration").ToString(), CultureInfo.InvariantCulture));
        Assert.InRange(Math.Abs(duration.TotalMilliseconds - (EndMs - StartMs)), 0, toleranceMs);
    }

    private static void AssertAudioTones(string path, bool includeFirstTrack)
    {
        const int rate = 8000;
        var raw = Path.ChangeExtension(path, ".pcm");
        var decoder = new ProcessStartInfo(Path.Combine(TestPaths.FFmpegDirectory, AppConstants.FFmpegExecutable))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            ArgumentList =
            {
                "-v", "error", "-i", path, "-t", "1", "-ac", "1",
                "-ar", rate.ToString(CultureInfo.InvariantCulture), "-f", "s16le", raw,
            },
        };
        using var process = Process.Start(decoder) ?? throw new InvalidOperationException("Could not decode the mix.");
        if (!process.WaitForExit(UiTiming.Timeout))
        {
            process.Kill();
            throw new TimeoutException("The audio decoder did not finish.");
        }

        Assert.Equal(0, process.ExitCode);
        var samples = File.ReadAllBytes(raw);
        Assert.Equal(rate * sizeof(short), samples.Length);
        // Compare both input tones with the empty band between them.
        var noise = Amplitude(660);
        var first = Amplitude(440);
        var second = Amplitude(880);
        Assert.True(second > 10 * noise, "The second audio track is missing.");
        if (includeFirstTrack)
        {
            Assert.True(first > 10 * noise, "The first audio track is missing.");
        }
        else
        {
            Assert.True(first < second / 100, "The share copy contains the excluded track.");
        }

        double Amplitude(int frequency)
        {
            double real = 0, imaginary = 0;
            for (var i = 0; i < rate; i++)
            {
                var sample = BitConverter.ToInt16(samples, i * sizeof(short));
                var (sin, cos) = Math.SinCos(Math.Tau * frequency * i / rate);
                real += sample * cos;
                imaginary += sample * sin;
            }

            return Math.Sqrt(real * real + imaginary * imaginary);
        }
    }

    private static JsonDocument Probe(string path)
    {
        Assert.True(File.Exists(path), $"Save did not create {Path.GetFileName(path)}.");
        var startInfo = new ProcessStartInfo(Path.Combine(TestPaths.FFmpegDirectory, AppConstants.FFprobeExecutable))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            ArgumentList =
            {
                "-v", "error", "-of", "json", "-show_entries",
                "stream=codec_type,codec_name,codec_tag_string,height,avg_frame_rate,duration", path,
            },
        };
        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Could not start ffprobe.");
        if (!process.WaitForExit(UiTiming.Timeout))
        {
            process.Kill();
            throw new TimeoutException("ffprobe did not finish.");
        }

        Assert.Equal(0, process.ExitCode);
        return JsonDocument.Parse(process.StandardOutput.ReadToEnd());
    }
}
