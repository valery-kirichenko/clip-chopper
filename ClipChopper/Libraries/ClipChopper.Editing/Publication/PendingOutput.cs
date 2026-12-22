using System;
using System.IO;
using ClipChopper.Domain;

namespace ClipChopper.Editing.Publication;

internal sealed class PendingOutput : IDisposable
{
    private readonly PlannedFile _file;
    private bool _published;
    private bool _disposed;

    public PendingOutput(PlannedFile file, string? folderToCreate)
    {
        _file = file;
        try
        {
            if (folderToCreate != null)
            {
                // The parent can disappear while FFprobe reads the recording.
                if (!Directory.Exists(Path.GetDirectoryName(folderToCreate)))
                {
                    throw new DirectoryNotFoundException($"The parent of {folderToCreate} is unavailable. Choose another save folder.");
                }
                Directory.CreateDirectory(folderToCreate);
            }

            using var reservation = File.Open(TemporaryPath, FileMode.CreateNew);
        }
        catch (UnauthorizedAccessException error)
        {
            var folder = Path.GetDirectoryName(file.FullPath);
            throw new UnauthorizedAccessException($"Cannot write to {folder}. Choose another folder in Advanced Save.", error);
        }
    }

    public string TemporaryPath => _file.TemporaryPath;

    public string Publish()
    {
        // Only a path confirmed in the picker can replace an existing file.
        if (_file.Selection != null)
        {
            _file.Selection.Publish(TemporaryPath);
            _published = true;
            return _file.FullPath;
        }

        for (var index = 0; ; index++)
        {
            var destination = _file.Candidate(index);
            try
            {
                File.Move(TemporaryPath, destination);
                _published = true;
                return destination;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException &&
                (File.Exists(destination) || Directory.Exists(destination)))
            {
                // Another export claimed this name after the preview.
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
