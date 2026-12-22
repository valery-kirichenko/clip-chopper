using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace ClipChopper.Editing.Publication;

// FILE_ID_INFO identifies a file even through another drive letter or directory junction.
[StructLayout(LayoutKind.Sequential)]
internal readonly partial record struct FileId(ulong Volume, Guid Identifier)
{
    public static FileId Read(SafeFileHandle handle) =>
        TryRead(handle) ?? throw new IOException("Cannot verify the selected file.", new Win32Exception(Marshal.GetLastPInvokeError()));

    public static FileId? TryRead(SafeFileHandle handle)
    {
        const int fileIdInfo = 18;
        return GetFileInformationByHandleEx(handle, fileIdInfo, out var id, Marshal.SizeOf<FileId>()) ? id : null;
    }

    public void DeleteIfUnchanged(string path)
    {
        const uint delete = 0x00010000;
        const uint readAttributes = 0x80;
        const uint openReparsePoint = 0x00200000;
        using var file = CreateFileW(path, delete | readAttributes, FileShare.ReadWrite | FileShare.Delete,
            IntPtr.Zero, FileMode.Open, openReparsePoint, IntPtr.Zero);
        if (file.IsInvalid || TryRead(file) != this)
        {
            return;
        }

        // Delete through the checked handle. The path can already refer to a different file.
        const int fileDispositionInfo = 4;
        byte deleteFile = 1;
        _ = SetFileInformationByHandle(file, fileDispositionInfo, in deleteFile, sizeof(byte));
    }

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeFileHandle CreateFileW(
        string path, uint access, FileShare share, IntPtr security, FileMode mode, uint flags, IntPtr template);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetFileInformationByHandle(SafeFileHandle file, int infoClass, in byte deleteFile, int size);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetFileInformationByHandleEx(SafeFileHandle file, int infoClass, out FileId info, int size);
}
