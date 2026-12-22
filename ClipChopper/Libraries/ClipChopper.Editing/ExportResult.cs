using ClipChopper.Compression.TargetSize;
using ClipChopper.Domain.Media;

namespace ClipChopper.Editing;

public sealed record ExportResult(string? TrimPath, string? SharePath, string? HistoryWarning)
{
    public string? Error { get; init; }
    public VideoEncoder? UnavailableEncoder { get; init; }
    public bool Cancelled { get; init; }
    public TargetSizeResult? TargetSize { get; init; }
}
