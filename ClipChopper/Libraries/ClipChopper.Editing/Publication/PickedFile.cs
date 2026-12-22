using System;
using System.IO;

namespace ClipChopper.Editing.Publication;

// Snapshot the picker result before any more asynchronous work.
public sealed class PickedFile
{
    private readonly PickedFileSnapshot? _confirmed;

    public PickedFile(string path)
    {
        Path = path;
        if (File.Exists(path))
        {
            _confirmed = Inspect(path);
        }
    }

    public string Path { get; }

    internal bool IsSource(string source) =>
        string.Equals(source, System.IO.Path.GetFullPath(Path), StringComparison.OrdinalIgnoreCase) ||
        (_confirmed != null && _confirmed.Id == Inspect(source).Id);

    internal void Publish(string temporaryPath)
    {
        if (_confirmed != null && _confirmed != Inspect(Path))
        {
            throw new IOException("The selected file changed. Choose a destination again.");
        }

        File.Move(temporaryPath, Path, overwrite: _confirmed != null);
    }

    private static PickedFileSnapshot Inspect(string path)
    {
        using var handle = File.OpenHandle(path, share: FileShare.ReadWrite | FileShare.Delete);
        return new PickedFileSnapshot(FileId.Read(handle), RandomAccess.GetLength(handle), File.GetLastWriteTimeUtc(handle));
    }
}
