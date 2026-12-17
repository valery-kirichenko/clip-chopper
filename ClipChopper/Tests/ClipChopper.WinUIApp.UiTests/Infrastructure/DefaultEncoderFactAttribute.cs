using ClipChopper.Configuration;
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
        if (ClipProbe.TryEncodeFrame(encoder, out var log))
        {
            return;
        }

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
