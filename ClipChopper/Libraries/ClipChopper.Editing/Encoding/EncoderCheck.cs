using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using ClipChopper.Configuration;

namespace ClipChopper.Editing.Encoding;

public sealed class EncoderCheck : IDisposable
{
    private readonly string _executable;
    private readonly IReadOnlyList<string> _candidates;
    private volatile bool _disposed;

    public EncoderCheck(string folder, IReadOnlyList<string> candidates)
    {
        _executable = Path.Combine(folder, AppConstants.FFmpegExecutable);
        _candidates = [.. candidates];
        Current = Start();
    }

    public Task<IReadOnlySet<string>> Current { get; private set; }

    internal IReadOnlySet<string> AudioEncoders { get; private set; } = new HashSet<string>();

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
        // Allow one active probe to drain, then allow its bounded exit wait.
        if (!Current.Wait(AppConstants.EncoderCheckTimeout + AppConstants.EncoderCheckTimeout))
        {
            Failure = "The encoder check did not stop in time.";
        }
    }

    private Task<IReadOnlySet<string>> Start()
    {
        if (_candidates.Count == 0)
        {
            return Task.FromResult<IReadOnlySet<string>>(new HashSet<string>());
        }

        return Task.Run(CheckAsync);
    }

    private async Task<IReadOnlySet<string>> CheckAsync()
    {
        try
        {
            return await FindAvailableEncodersAsync();
        }
        catch (TimeoutException error)
        {
            Failure = error.Message;
            return new HashSet<string>();
        }
    }

    private async Task<IReadOnlySet<string>> FindAvailableEncodersAsync()
    {
        var available = new HashSet<string>();
        var listing = await RunAsync("-encoders");
        if (listing == null)
        {
            return available;
        }

        var listed = new HashSet<string>();
        var audio = new HashSet<string>();
        foreach (var line in listing.Split('\n'))
        {
            if (line.Split(' ', StringSplitOptions.RemoveEmptyEntries) is not [var flags, var name, ..])
            {
                continue;
            }

            if (flags.StartsWith('V'))
            {
                listed.Add(name);
            }
            else if (flags.StartsWith('A'))
            {
                audio.Add(name);
            }
        }

        AudioEncoders = audio;

        // A build can list NVENC even on a PC without a compatible GPU.
        foreach (var encoder in _candidates)
        {
            if (listed.Contains(encoder) && await RunAsync($"-f lavfi -i color=s=640x360 -frames:v 1 -c:v {encoder} -f null -") != null)
            {
                available.Add(encoder);
            }
        }

        return available;
    }

    private async Task<string?> RunAsync(string arguments)
    {
        if (_disposed)
        {
            return null;
        }

        using var process = new Process();
        process.StartInfo = new ProcessStartInfo(_executable, $"-nostdin -hide_banner -loglevel quiet {arguments}")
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
