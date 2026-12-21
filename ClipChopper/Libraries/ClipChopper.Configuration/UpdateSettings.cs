namespace ClipChopper.Configuration;

public sealed record UpdateSettings
{
    public bool CheckDaily { get; init; }
}

internal sealed class UpdateSettingsInput
{
    public string? CheckDaily { get; set; }

    public UpdateSettings Bind() => new()
    {
        CheckDaily = bool.TryParse(CheckDaily, out var enabled) && enabled,
    };
}
