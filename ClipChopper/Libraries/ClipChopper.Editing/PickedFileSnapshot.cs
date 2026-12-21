using System;

namespace ClipChopper.Editing;

internal sealed record PickedFileSnapshot(FileId Id, long Length, DateTime Written);
