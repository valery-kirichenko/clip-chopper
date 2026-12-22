namespace ClipChopper.Configuration;

public enum ReleaseChannel
{
    Stable,
    PreRelease,
}

public sealed record UpdateSettings
{
    public bool CheckDaily { get; init; }
    public ReleaseChannel Channel { get; init; } = ReleaseChannel.Stable;
}
