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

    // Apply a reply or notice only to fields that still match the original request.
    public UpdateCheckState Merge(UpdateCheckState previous, UpdateCheckState next)
    {
        var sameRequest = Channel == previous.Channel && LastAttempt == previous.LastAttempt;
        var sameRelease = Channel != previous.Channel || Latest == previous.Latest;
        return this with
        {
            Latest = sameRequest && Latest == previous.Latest ? next.Latest : Latest,
            RetryAt = next.RetryAt > RetryAt ? next.RetryAt : RetryAt,
            NotifiedStable = sameRelease && NotifiedStable == previous.NotifiedStable ? next.NotifiedStable : NotifiedStable,
            NotifiedPreview = sameRelease && NotifiedPreview == previous.NotifiedPreview ? next.NotifiedPreview : NotifiedPreview,
        };
    }
}
