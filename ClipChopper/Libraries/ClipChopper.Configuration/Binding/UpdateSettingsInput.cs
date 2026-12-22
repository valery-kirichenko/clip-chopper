using System;

namespace ClipChopper.Configuration.Binding;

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
