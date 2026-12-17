using System;
using System.IO;

namespace ClipChopper.WinUIApp
{
    internal sealed class CrashLog
    {
        private readonly string _directory;

        public CrashLog(string directory)
        {
            _directory = directory;
        }

        public void Write(Exception error)
        {
            try
            {
                Directory.CreateDirectory(_directory);
                var path = Path.Combine(_directory, "crash.log");
                // The process may exit as soon as the exception handler returns.
                File.AppendAllText(path, $"{DateTimeOffset.UtcNow:O} {error}{Environment.NewLine}");
            }
            catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
            {
                // A missing or unwritable log must not replace the original exception.
            }
        }
    }
}
