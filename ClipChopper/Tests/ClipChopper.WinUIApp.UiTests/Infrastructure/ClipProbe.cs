using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using ClipChopper.Configuration;
using ClipChopper.WinUIApp.UiTests.Driver;
using Xunit;
using static ClipChopper.WinUIApp.UiTests.Infrastructure.TestClipFixture;

namespace ClipChopper.WinUIApp.UiTests.Infrastructure;

internal static class ClipProbe
{
    internal static bool TryEncodeFrame(string encoder, out string log)
    {
        var startInfo = new ProcessStartInfo(FFmpegPath)
        {
            ArgumentList =
            {
                "-v", "error", "-f", "lavfi", "-i", "testsrc2=size=640x360",
                "-frames:v", "1", "-c:v", encoder, "-f", "null", "-",
            },
        };
        var result = MediaTool.Run(startInfo, $"{encoder} probe", UiTiming.Timeout);
        log = result.Error;
        return result.ExitCode == 0;
    }

    internal static void AssertMarkedDuration(JsonElement video, int toleranceMs) =>
        AssertMarkedDuration(video, toleranceMs, StartMs);

    internal static void AssertMarkedDuration(JsonElement video, int toleranceMs, int startMs)
    {
        var duration = TimeSpan.FromSeconds(double.Parse(video.GetProperty("duration").ToString(), CultureInfo.InvariantCulture));
        Assert.InRange(Math.Abs(duration.TotalMilliseconds - (EndMs - startMs)), 0, toleranceMs);
    }

    internal static void AssertAudioTones(string path, bool includeFirstTrack)
    {
        AssertAudioTones(path, 0, includeFirstTrack ? [440, 880] : [880]);
    }

    internal static void AssertAudioTones(string path, int track, params int[] expected)
    {
        const int rate = 8000;
        var raw = Path.ChangeExtension(path, $"{track}.pcm");
        var decoder = new ProcessStartInfo(Path.Combine(TestPaths.FFmpegDirectory, AppConstants.FFmpegExecutable))
        {
            ArgumentList =
            {
                "-v", "error", "-i", path, "-map", $"0:a:{track}", "-t", "2", "-ac", "1",
                "-ar", rate.ToString(CultureInfo.InvariantCulture), "-f", "s16le", raw,
            },
        };
        var result = MediaTool.Run(decoder, "audio decode", UiTiming.Timeout);
        Assert.True(result.ExitCode == 0, result.Error);
        var samples = File.ReadAllBytes(raw);
        // Audio timestamps can shift by a few samples. Analyze the first full second.
        Assert.True(samples.Length >= rate * sizeof(short), "The clip has less than one second of audio.");
        var noise = Amplitude(660);
        var tones = expected.Select(Amplitude).ToArray();
        var weakest = tones.Min();
        Assert.True(weakest > 10 * noise && weakest > tones.Max() / 10, $"Track {track} in {path} lacks an expected tone.");
        foreach (var frequency in new[] { 440, 880, 1200 }.Except(expected))
        {
            Assert.True(Amplitude(frequency) < weakest / 100, $"Track {track} in {path} contains the excluded {frequency} Hz tone.");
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

    internal static string FirstVideoPacketHash(string path, int startMs)
    {
        var seconds = TimeSpan.FromMilliseconds(startMs).TotalSeconds.ToString(CultureInfo.InvariantCulture);
        string[] fields =
        [
            "-show_entries", "packet=data_hash", "-show_data_hash", "SHA256",
            "-select_streams", "v:0", "-read_intervals", seconds + "%+#1",
        ];
        using var probe = Probe(path, fields);
        var packet = Assert.Single(probe.RootElement.GetProperty("packets").EnumerateArray());
        return packet.GetProperty("data_hash").ToString();
    }

    internal static JsonDocument Probe(string path)
    {
        return Probe(path, "-show_entries", "stream=codec_type,codec_name,codec_tag_string,width,height,avg_frame_rate,duration:stream_tags=encoder");
    }

    private static JsonDocument Probe(string path, params string[] arguments)
    {
        Assert.True(File.Exists(path), $"Save did not create {Path.GetFileName(path)}.");
        var startInfo = new ProcessStartInfo(Path.Combine(TestPaths.FFmpegDirectory, AppConstants.FFprobeExecutable))
        {
            ArgumentList = { "-v", "error", "-of", "json" },
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        startInfo.ArgumentList.Add(path);
        var result = MediaTool.Run(startInfo, "ffprobe", UiTiming.Timeout);
        Assert.True(result.ExitCode == 0, result.Error);
        return JsonDocument.Parse(result.Output);
    }
}
