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
