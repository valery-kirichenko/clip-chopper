using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using ClipChopper.Configuration;
using ClipChopper.Domain;

namespace ClipChopper.WinUIApp
{
    internal sealed class EncoderCheck : IDisposable
    {
        private readonly CancellationTokenSource _stop = new();
        private readonly string _executable;
        private bool _disposed;

        public EncoderCheck(string folder)
        {
            _executable = Path.Combine(folder, AppConstants.FFmpegExecutable);
            Current = Start();
        }

        public Task<IReadOnlySet<string>> Current { get; private set; }

        public void Refresh()
        {
            if (!_disposed && Current.IsCompleted)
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
            _stop.Dispose();
        }

        private Task<IReadOnlySet<string>> Start()
        {
            var token = _stop.Token;
            return Task.Run(() => CheckAsync(arguments => RunAsync(_executable, arguments, token)));
        }

        internal static async Task<IReadOnlySet<string>> CheckAsync(Func<string, Task<string?>> run)
        {
            var available = new HashSet<string>();
            var listing = await run("-encoders");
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
                if (listed.Contains(encoder) && await run($"-f lavfi -i color=s=640x360 -frames:v 1 -c:v {encoder} -f null -") != null)
                {
                    available.Add(encoder);
                }
            }

            return available;
        }

        internal static async Task<string?> RunAsync(string executable, string arguments, CancellationToken token)
        {
            if (token.IsCancellationRequested)
            {
                return null;
            }

            using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
            limit.CancelAfter(AppConstants.EncoderCheckTimeout);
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
                using var stop = limit.Token.Register(() =>
                {
                    try
                    {
                        process.Kill();
                    }
                    catch (Exception error) when (error is InvalidOperationException or Win32Exception)
                    {
                        // The process may already have exited.
                    }
                });
                var output = await process.StandardOutput.ReadToEndAsync(limit.Token);
                await process.WaitForExitAsync(limit.Token);
                return process.ExitCode == 0 ? output : null;
            }
            catch (Exception error) when (error is IOException or Win32Exception or OperationCanceledException)
            {
                return null;
            }
        }
    }
}
