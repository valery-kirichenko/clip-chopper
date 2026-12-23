namespace ClipChopper.Editing.Planning;

public sealed record OutputSummary(int? FileCount, bool Duplicate, string? FormatError)
{
    public string? FormatHint { get; init; }
}
