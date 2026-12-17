using System;
using System.IO;
using ClipChopper.Domain;

namespace ClipChopper.WinUIApp
{
    internal sealed class PendingOutput : IDisposable
    {
        private readonly string _trimPath;
        private readonly bool _replaceTrim;
        private bool _published;
        private bool _disposed;

        public PendingOutput(string trimPath, VideoExtension extension)
        {
            _trimPath = trimPath;
            _replaceTrim = File.Exists(trimPath);
            var directory = Path.GetDirectoryName(trimPath) ?? throw new ArgumentException("Missing output folder.", nameof(trimPath));
            Extension = extension;
            TemporaryPath = Path.Combine(directory, Path.GetRandomFileName() + extension.Suffix);
            using var reservation = File.Open(TemporaryPath, FileMode.CreateNew);
        }

        public VideoExtension Extension { get; }
        public string TemporaryPath { get; }

        public void PublishPicked()
        {
            // Only the path confirmed in the picker can replace an existing file.
            File.Move(TemporaryPath, _trimPath, overwrite: _replaceTrim);
            _published = true;
        }

        public string PublishQuick()
        {
            var extension = Path.GetExtension(_trimPath);
            var stem = Path.ChangeExtension(_trimPath, null);
            return PublishUnique(index => index == 0 ? _trimPath : $"{stem} ({index}){extension}");
        }

        public void PublishShare()
        {
            PublishUnique(index => SharePath(_trimPath, index));
        }

        public static string SharePath(string path, int index = 0)
        {
            var suffix = index == 0 ? ".share" : $".share_{index}";
            return Path.ChangeExtension(path, suffix + VideoExtension.Mp4.Suffix);
        }

        private string PublishUnique(Func<int, string> pathFor)
        {
            for (var index = 0; ; index++)
            {
                var destination = pathFor(index);
                try
                {
                    File.Move(TemporaryPath, destination);
                    _published = true;
                    return destination;
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException &&
                    (File.Exists(destination) || Directory.Exists(destination)))
                {
                    // The move is the first claim on the name. Another save may have finished first.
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
