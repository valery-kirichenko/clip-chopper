using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace ClipChopper.Editing
{
    // Snapshot the picker result before any more asynchronous work.
    public sealed partial class PickedFile
    {
        private readonly Snapshot? _confirmed;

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

        private sealed record Snapshot(FileId Id, long Length, DateTime Written);

        // FILE_ID_INFO identifies a file even through another drive letter or directory junction.
        [StructLayout(LayoutKind.Sequential)]
        private readonly record struct FileId(ulong Volume, Guid Identifier);

        private static Snapshot Inspect(string path)
        {
            using var handle = File.OpenHandle(path, share: FileShare.ReadWrite | FileShare.Delete);
            const int fileIdInfo = 18;
            if (!GetFileInformationByHandleEx(handle, fileIdInfo, out var id, Marshal.SizeOf<FileId>()))
            {
                throw new IOException("Cannot verify the selected file.", new Win32Exception(Marshal.GetLastPInvokeError()));
            }

            return new Snapshot(id, RandomAccess.GetLength(handle), File.GetLastWriteTimeUtc(handle));
        }

        [LibraryImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool GetFileInformationByHandleEx(SafeFileHandle file, int infoClass, out FileId info, int size);
    }
}
