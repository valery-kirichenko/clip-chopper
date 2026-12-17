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
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
            ArgumentList =
            {
                "-v", "error", "-f", "lavfi", "-i", "testsrc2=size=640x360",
                "-frames:v", "1", "-c:v", encoder, "-f", "null", "-",
            },
        };
        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Could not start FFmpeg.");
        var error = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(UiTiming.Timeout))
        {
            process.Kill();
            throw new TimeoutException($"The {encoder} probe did not finish.");
        }

        log = error.GetAwaiter().GetResult();
        return process.ExitCode == 0;
    }

    internal static void AssertMarkedDuration(JsonElement video, int toleranceMs, int startMs = StartMs)
    {
        var duration = TimeSpan.FromSeconds(double.Parse(video.GetProperty("duration").ToString(), CultureInfo.InvariantCulture));
        Assert.InRange(Math.Abs(duration.TotalMilliseconds - (EndMs - startMs)), 0, toleranceMs);
    }

    internal static void AssertAudioTones(string path, bool includeFirstTrack)
    {
        const int rate = 8000;
        var raw = Path.ChangeExtension(path, ".pcm");
        var decoder = new ProcessStartInfo(Path.Combine(TestPaths.FFmpegDirectory, AppConstants.FFmpegExecutable))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            ArgumentList =
            {
                "-v", "error", "-i", path, "-t", "2", "-ac", "1",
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
        // Audio timestamps can shift by a few samples. Analyze the first full second.
        Assert.True(samples.Length >= rate * sizeof(short), "The clip has less than one second of audio.");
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
        return Probe(path, "-show_entries", "stream=codec_type,codec_name,codec_tag_string,height,avg_frame_rate,duration:stream_tags=encoder");
    }

    private static JsonDocument Probe(string path, params string[] arguments)
    {
        Assert.True(File.Exists(path), $"Save did not create {Path.GetFileName(path)}.");
        var startInfo = new ProcessStartInfo(Path.Combine(TestPaths.FFmpegDirectory, AppConstants.FFprobeExecutable))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            ArgumentList = { "-v", "error", "-of", "json" },
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        startInfo.ArgumentList.Add(path);
        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Could not start ffprobe.");
        var output = process.StandardOutput.ReadToEndAsync();
        if (!process.WaitForExit(UiTiming.Timeout))
        {
            process.Kill();
            throw new TimeoutException("ffprobe did not finish.");
        }

        Assert.Equal(0, process.ExitCode);
        return JsonDocument.Parse(output.GetAwaiter().GetResult());
    }
}
