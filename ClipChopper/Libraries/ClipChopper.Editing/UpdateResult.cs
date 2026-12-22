using System;

namespace ClipChopper.Editing;

public sealed record UpdateResult(UpdateStatus Status)
{
    public ReleaseInfo? Release { get; init; }
    public DateTimeOffset? RetryAt { get; init; }
}
