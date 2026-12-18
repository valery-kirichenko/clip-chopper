using System.Diagnostics;
using ClipChopper.WinUIApp.UiTests.Driver;

namespace ClipChopper.WinUIApp.UiTests.Infrastructure;

internal sealed record MediaToolResult(int ExitCode, string Output, string Error);

internal static class MediaTool
{
    internal static MediaToolResult Run(ProcessStartInfo start, string operation)
    {
        using var process = new Process { StartInfo = start };
        return Run(process, operation, UiTiming.Timeout);
    }

    internal static MediaToolResult Run(Process process, string operation, TimeSpan timeout)
    {
        process.StartInfo.UseShellExecute = false;
        process.StartInfo.CreateNoWindow = true;
        process.StartInfo.RedirectStandardOutput = true;
        process.StartInfo.RedirectStandardError = true;
        RunSafety.ThrowIfStopped();
        if (!process.Start())
        {
            throw new InvalidOperationException($"Could not start {operation}.");
        }

        var child = $"{operation} (PID {process.Id})";
        RunSafety.Record($"Started {child}.");
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        var complete = Task.WhenAll(output, error, process.WaitForExitAsync());
        try
        {
            complete.WaitAsync(timeout).GetAwaiter().GetResult();
        }
        catch (TimeoutException exception)
        {
            StopAndWait(process, child, complete);
            throw new TimeoutException($"{child} exceeded {timeout}.", exception);
        }

        RunSafety.Record($"{child} exited with code {process.ExitCode}.");
        RunSafety.ThrowIfStopped();
        return new MediaToolResult(process.ExitCode, output.GetAwaiter().GetResult(), error.GetAwaiter().GetResult());
    }

    private static void StopAndWait(Process process, string child, Task complete)
    {
        try
        {
            if (!process.HasExited)
            {
                RunSafety.Record($"{child} timed out. Stopping the process tree.");
                process.Kill(entireProcessTree: true);
            }

            complete.WaitAsync(UiTiming.Timeout).GetAwaiter().GetResult();
            RunSafety.Record($"{child} exited with code {process.ExitCode} after a timeout.");
        }
        catch (Exception exception)
        {
            var reason = $"Could not confirm exit and output cleanup for {child}.";
            RunSafety.Stop(reason);
            throw new InvalidOperationException(reason, exception);
        }
    }
}
