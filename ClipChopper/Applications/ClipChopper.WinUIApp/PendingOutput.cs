using System;
using System.IO;

namespace ClipChopper.WinUIApp
{
    internal sealed class PendingOutput : IDisposable
    {
        private readonly string _trimPath;
        private readonly bool _replaceTrim;
        private bool _published;
        private bool _disposed;

        public PendingOutput(string trimPath, string extension)
        {
            _trimPath = trimPath;
            _replaceTrim = File.Exists(trimPath);
            var directory = Path.GetDirectoryName(trimPath) ?? throw new ArgumentException("Missing output folder.", nameof(trimPath));
            TemporaryPath = Path.Combine(directory, Path.GetRandomFileName() + extension);
            using var reservation = File.Open(TemporaryPath, FileMode.CreateNew);
        }

        public string TemporaryPath { get; }

        public void PublishTrim()
        {
            // Only the path confirmed in the picker can replace an existing file.
            File.Move(TemporaryPath, _trimPath, overwrite: _replaceTrim);
            _published = true;
        }

        public void PublishShare()
        {
            for (var index = 0; ; index++)
            {
                var suffix = index == 0 ? ".share.mp4" : $".share_{index}.mp4";
                var destination = Path.ChangeExtension(_trimPath, suffix);
                try
                {
                    File.Move(TemporaryPath, destination);
                    _published = true;
                    return;
                }
                catch (IOException) when (File.Exists(destination) || Directory.Exists(destination))
                {
                    // Another save can take the name while FFmpeg runs.
                }
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            if (_published || !File.Exists(TemporaryPath))
            {
                return;
            }

            try
            {
                File.Delete(TemporaryPath);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // A failed cleanup must not hide the original save error.
            }
        }
    }
}
