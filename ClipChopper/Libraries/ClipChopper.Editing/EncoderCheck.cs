using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using ClipChopper.Configuration;
using ClipChopper.Domain;

namespace ClipChopper.Editing;

public sealed class EncoderCheck : IDisposable
{
    private readonly CancellationTokenSource _stop = new();
    private readonly string _executable;
    private readonly Func<string, string, CancellationToken, Task<string?>>? _probe;
    private bool _disposed;

    public EncoderCheck(string folder) : this(folder, RunAsync)
    {
    }

    internal EncoderCheck(string folder, Func<string, string, CancellationToken, Task<string?>>? probe)
    {
        _executable = Path.Combine(folder, AppConstants.FFmpegExecutable);
        _probe = probe;
        Current = Start();
    }

    public static EncoderCheck ForSoftwareTests(string folder) => new(folder, probe: null);

    public Task<IReadOnlySet<string>> Current { get; private set; }

    public string? Failure { get; private set; }

    public void Refresh()
    {
        if (!_disposed && Current.IsCompleted && Failure == null)
        {
            Current = Start();
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _stop.Cancel();
        // Allow one active probe to drain, then allow its bounded exit wait.
        if (!Current.Wait(AppConstants.EncoderCheckTimeout + AppConstants.EncoderCheckTimeout))
        {
            Failure = "The encoder check did not stop in time.";
        }
        _stop.Dispose();
    }

    private Task<IReadOnlySet<string>> Start()
    {
        if (_probe == null)
        {
            HashSet<string> software = File.Exists(_executable) ? ["libx264", "libx265"] : [];
            return Task.FromResult<IReadOnlySet<string>>(software);
        }

        var token = _stop.Token;
        return Task.Run(async () =>
        {
            try
            {
                return await CheckAsync(ProbeAsync);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                return new HashSet<string>();
            }
            catch (TimeoutException error)
            {
                Failure = error.Message;
                return new HashSet<string>();
            }
        });

        Task<string?> ProbeAsync(string arguments)
        {
            token.ThrowIfCancellationRequested();
            return _probe(_executable, arguments, token);
        }
    }

    private static async Task<IReadOnlySet<string>> CheckAsync(Func<string, Task<string?>> probe)
    {
        var available = new HashSet<string>();
        var listing = await probe("-encoders");
        if (listing == null)
        {
            return available;
        }

        var listed = new HashSet<string>();
        foreach (var line in listing.Split('\n'))
        {
            if (line.Split(' ', StringSplitOptions.RemoveEmptyEntries) is [var flags, var name, ..] && flags.StartsWith('V'))
            {
                listed.Add(name);
            }
        }

        // A build can list NVENC even on a PC without a compatible GPU.
        foreach (var encoder in VideoSettings.Encoders)
        {
            if (listed.Contains(encoder) && await probe($"-f lavfi -i color=s=640x360 -frames:v 1 -c:v {encoder} -f null -") != null)
            {
                available.Add(encoder);
            }
        }

        return available;
    }

    private static async Task<string?> RunAsync(string executable, string arguments, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var process = new Process();
        process.StartInfo = new ProcessStartInfo(executable, $"-nostdin -hide_banner -loglevel quiet {arguments}")
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
        };
        try
        {
            process.Start();
        }
        catch (Win32Exception)
        {
            return null;
        }

        var output = process.StandardOutput.ReadToEndAsync();
        var complete = Task.WhenAll(output, process.WaitForExitAsync());
        try
        {
            await complete.WaitAsync(AppConstants.EncoderCheckTimeout);
            return process.ExitCode == 0 ? await output : null;
        }
        catch (Exception error) when (error is TimeoutException or IOException or Win32Exception)
        {
            await StopAndWaitAsync(process, complete);
            return null;
        }
    }

    private static async Task StopAndWaitAsync(Process process, Task complete)
    {
        try
        {
            process.Kill();
        }
        catch (Exception error) when (error is InvalidOperationException or Win32Exception)
        {
            // The process can exit between the timeout and Kill.
        }

        try
        {
            await complete.WaitAsync(AppConstants.EncoderCheckTimeout);
        }
        catch (IOException) when (process.HasExited)
        {
            // A failed pipe read does not leave a running process.
        }
        catch (Exception error) when (error is TimeoutException or IOException or Win32Exception)
        {
            throw new TimeoutException($"Cannot confirm that FFmpeg process {process.Id} exited. Restart Clip Chopper before checking encoders again.", error);
        }
    }
}
