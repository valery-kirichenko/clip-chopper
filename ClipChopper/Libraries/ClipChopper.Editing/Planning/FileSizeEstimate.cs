namespace ClipChopper.Editing.Planning;

/// <summary>A predicted file size. The warning identifies audio that the estimate excludes.</summary>
public sealed record FileSizeEstimate(long Bytes, string? Warning);
