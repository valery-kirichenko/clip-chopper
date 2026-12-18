using System.Diagnostics;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Windows.Win32;
using Windows.Win32.System.Threading;

namespace ClipChopper.WinUIApp.UiTests.Platform;

internal static class AppProcessStarter
{
    public static StartedProcess Start(string exePath, IReadOnlyList<string> arguments, string? desktopName, TimeSpan cleanupTimeout)
    {
        RunSafety.ThrowIfStopped();
        var info = StartSuspended(exePath, arguments, desktopName);
        Process? process = null;
        KillOnCloseJob? job = null;
        try
        {
            process = Process.GetProcessById((int) info.dwProcessId);
            job = KillOnCloseJob.Assign(process);
            if (PInvoke.ResumeThread(info.hThread) == uint.MaxValue)
            {
                throw Win32Errors.CreateFromLastCall(nameof(PInvoke.ResumeThread));
            }

            return new StartedProcess(process, job);
        }
        catch
        {
            // The raw handle also covers a failure in GetProcessById.
            if (!PInvoke.TerminateProcess(info.hProcess, 1) || process == null || !process.WaitForExit(cleanupTimeout))
            {
                RunSafety.Stop($"Cannot confirm exit of the suspended editor (PID {info.dwProcessId}) after startup failed.");
            }

            job?.Dispose();
            process?.Dispose();
            throw;
        }
        finally
        {
            PInvoke.CloseHandle(info.hThread);
            PInvoke.CloseHandle(info.hProcess);
        }
    }

    private static unsafe PROCESS_INFORMATION StartSuspended(string exePath, IReadOnlyList<string> arguments, string? desktopName)
    {
        // CreateProcess needs a writable command line with a null terminator.
        Span<char> commandLine = (CommandLineText.Join([exePath, .. arguments]) + '\0').ToCharArray();
        fixed (char* desktop = desktopName)
        {
            var startup = new STARTUPINFOW
            {
                cb = (uint) sizeof(STARTUPINFOW),
                lpDesktop = desktop,
            };
            var created = PInvoke.CreateProcess(
                exePath,
                ref commandLine,
                lpProcessAttributes: null,
                lpThreadAttributes: null,
                bInheritHandles: false,
                PROCESS_CREATION_FLAGS.CREATE_SUSPENDED,
                lpEnvironment: null,
                Path.GetDirectoryName(exePath),
                in startup,
                out var info
            );
            return created ? info : throw Win32Errors.CreateFromLastCall(nameof(PInvoke.CreateProcess));
        }
    }
}
