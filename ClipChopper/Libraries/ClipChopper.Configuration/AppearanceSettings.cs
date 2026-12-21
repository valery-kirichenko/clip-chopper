using System;
using FluentValidation;

namespace ClipChopper.Configuration;

public enum AppTheme
{
    System,
    Light,
    Dark,
}

public sealed record AppearanceSettings
{
    public AppTheme Theme { get; init; } = AppTheme.System;
    public bool UseMicaAlt { get; init; }
}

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

internal sealed class AppearanceSettingsValidator : AbstractValidator<AppearanceSettings>
{
    public AppearanceSettingsValidator()
    {
        RuleFor(appearance => appearance.Theme).IsInEnum();
    }
}
