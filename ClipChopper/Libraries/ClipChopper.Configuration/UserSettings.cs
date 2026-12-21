namespace ClipChopper.Configuration;

public sealed record UserSettings
{
    public FilesSettings Files { get; init; } = new();
    public EditorSettings Editor { get; init; } = new();
    public AppearanceSettings Appearance { get; init; } = new();
    public SavingSettings Saving { get; init; } = new();
    public UpdateSettings Updates { get; init; } = new();
}

// The generated binder needs setters for nested values. Bind text first to isolate conversion failures.
internal sealed class UserSettingsInput
{
    public FilesSettingsInput Files { get; set; } = new();
    public EditorSettingsInput Editor { get; set; } = new();
    public AppearanceSettingsInput Appearance { get; set; } = new();
    public SavingSettingsInput Saving { get; set; } = new();
    public UpdateSettingsInput Updates { get; set; } = new();
}
