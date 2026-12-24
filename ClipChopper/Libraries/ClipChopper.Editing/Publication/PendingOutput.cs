using System;
using System.IO;
using Microsoft.Win32.SafeHandles;

namespace ClipChopper.Editing.Publication;

internal sealed class PendingOutput : IDisposable
{
    private readonly PlannedFile _file;
    private readonly FileId? _reservation;
    private SafeFileHandle? _retained;
    private bool _published;
    private bool _disposed;

    public PendingOutput(PlannedFile file, string? folderToCreate, bool verifyIdentity)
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
            _reservation = verifyIdentity ? FileId.Read(reservation.SafeFileHandle) : FileId.TryRead(reservation.SafeFileHandle);
        }
        catch (UnauthorizedAccessException error)
        {
            var folder = Path.GetDirectoryName(file.FullPath);
            throw new UnauthorizedAccessException($"Cannot write to {folder}. Choose another folder in Advanced Save.", error);
        }
    }

    public string TemporaryPath => _file.TemporaryPath;
    public string FileName => Path.GetFileName(_file.FullPath);

    public long ProtectContents()
    {
        // Keep the measured bytes stable until publication, even while a later pass runs.
        _retained = File.OpenHandle(TemporaryPath, share: FileShare.Read | FileShare.Delete);
        if (FileId.Read(_retained) != _reservation)
        {
            throw new IOException("Another file replaced the temporary export.");
        }
        return RandomAccess.GetLength(_retained);
    }

    public void VerifyIdentity()
    {
        if (_reservation is { } expected)
        {
            using var handle = File.OpenHandle(TemporaryPath, share: FileShare.ReadWrite | FileShare.Delete);
            if (FileId.Read(handle) != expected)
            {
                throw new IOException("Another file replaced the temporary export.");
            }
        }
    }

    public string Publish()
    {
        VerifyIdentity();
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
        _retained?.Dispose();
        if (!_published)
        {
            _reservation?.DeleteIfUnchanged(TemporaryPath);
        }
    }
}
