using System.Diagnostics;
using ClipChopper.Configuration;
using ClipChopper.WinUIApp.UiTests.Driver;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Infrastructure;

public sealed class DefaultEncoderFactAttribute : FactAttribute
{
    public DefaultEncoderFactAttribute()
    {
        var encoder = new SettingsFile(null).Load().VideoSettings.Encoder;
        if (!encoder.EndsWith("_nvenc", StringComparison.Ordinal))
        {
            return;
        }

        // Probe one frame without the app's arguments. Errors in the real save must fail the test.
        var startInfo = new ProcessStartInfo(TestClipFixture.FFmpegPath)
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
            throw new TimeoutException("The NVENC probe did not finish.");
        }

        if (process.ExitCode == 0)
        {
            return;
        }

        var log = error.GetAwaiter().GetResult();
        string[] unsupported =
        [
            "Cannot load nvcuda.dll",
            "Cannot load nvEncodeAPI64.dll",
            "No capable devices found",
            "CUDA_ERROR_NO_DEVICE",
            "Driver does not support the required nvenc API version",
        ];
        var reason = unsupported.FirstOrDefault(message => log.Contains(message, StringComparison.OrdinalIgnoreCase));
        if (reason != null)
        {
            Skip = $"{encoder} is unavailable. FFmpeg reported: {reason}.";
        }
    }
}
