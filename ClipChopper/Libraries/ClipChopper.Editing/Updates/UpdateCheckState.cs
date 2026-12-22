using System;
using ClipChopper.Configuration;

namespace ClipChopper.Editing.Updates;

internal sealed record UpdateCheckState
{
    public DateTimeOffset LastAttempt { get; init; }
    public DateTimeOffset RetryAt { get; init; }
    public ReleaseInfo? Latest { get; init; }
    public string? NotifiedStable { get; init; }
    public string? NotifiedPreview { get; init; }
    public ReleaseChannel Channel { get; init; }
}
