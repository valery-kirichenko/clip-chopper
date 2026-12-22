using System;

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

internal sealed class UpdateSettingsInput
{
    public string? CheckDaily { get; set; }
    public string? Channel { get; set; }

    public UpdateSettings Bind() => new()
    {
        CheckDaily = bool.TryParse(CheckDaily, out var enabled) && enabled,
        Channel = string.Equals(Channel, nameof(ReleaseChannel.PreRelease), StringComparison.OrdinalIgnoreCase)
            ? ReleaseChannel.PreRelease
            : ReleaseChannel.Stable,
    };
}
