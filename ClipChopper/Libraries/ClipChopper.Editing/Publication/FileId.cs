using System;
using System.Runtime.InteropServices;

namespace ClipChopper.Editing.Publication;

// FILE_ID_INFO identifies a file even through another drive letter or directory junction.
[StructLayout(LayoutKind.Sequential)]
internal readonly record struct FileId(ulong Volume, Guid Identifier);
