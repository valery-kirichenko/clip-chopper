using System;

namespace ClipChopper.Editing.Publication;

internal sealed record PickedFileSnapshot(FileId Id, long Length, DateTime Written);
