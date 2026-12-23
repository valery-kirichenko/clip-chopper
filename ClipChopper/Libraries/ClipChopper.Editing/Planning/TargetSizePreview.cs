namespace ClipChopper.Editing.Planning;

public sealed record TargetSizePreview(int? VideoKbps, FileSizeEstimate? Estimate, string? Error);
