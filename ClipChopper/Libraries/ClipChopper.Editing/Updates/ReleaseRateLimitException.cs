using System;

namespace ClipChopper.Editing.Updates;

public sealed class ReleaseRateLimitException(DateTimeOffset retryAt) : Exception("GitHub limited the update request.")
{
    public DateTimeOffset RetryAt { get; } = retryAt;
}
