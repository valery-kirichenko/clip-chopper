using System.Diagnostics;
using Windows.Win32;
using Windows.Win32.Security;

namespace ClipChopper.WinUIApp.UiTests.Platform;

internal static class ProcessElevation
{
    public static unsafe bool IsElevated(Process process)
    {
        if (!PInvoke.OpenProcessToken(process.SafeHandle, TOKEN_ACCESS_MASK.TOKEN_QUERY, out var token))
        {
            throw Win32Errors.CreateFromLastCall(nameof(PInvoke.OpenProcessToken));
        }

        using (token)
        {
            TOKEN_ELEVATION elevation;
            if (!PInvoke.GetTokenInformation(token, TOKEN_INFORMATION_CLASS.TokenElevation, &elevation, (uint) sizeof(TOKEN_ELEVATION), out _))
            {
                throw Win32Errors.CreateFromLastCall(nameof(PInvoke.GetTokenInformation));
            }

            return elevation.TokenIsElevated != 0;
        }
    }
}
