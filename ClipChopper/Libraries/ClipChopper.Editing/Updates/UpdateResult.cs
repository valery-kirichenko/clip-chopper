using System;

namespace ClipChopper.Editing.Updates;

public sealed record UpdateResult(UpdateStatus Status)
{
    public ReleaseInfo? Release { get; init; }
    public DateTimeOffset? RetryAt { get; init; }
}
