using ClipChopper.Compression.TargetSize;

namespace ClipChopper.Editing.Publication;

internal sealed record PublishedShare(string Path, TargetSizeResult? Size);
