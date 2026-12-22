using System;

namespace ClipChopper.Configuration.Binding;

internal sealed class AppearanceSettingsInput
{
    public string? Theme { get; set; }
    public string? UseMicaAlt { get; set; }

    public AppearanceSettings Bind(AppearanceSettings defaults) => new()
    {
        Theme = Enum.TryParse<AppTheme>(Theme, out var theme) && theme.ToString() == Theme ? theme : defaults.Theme,
        UseMicaAlt = bool.TryParse(UseMicaAlt, out var enabled) ? enabled : defaults.UseMicaAlt,
    };
}
