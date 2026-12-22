namespace ClipChopper.Configuration;

public sealed record UserSettings
{
    public FilesSettings Files { get; init; } = new();
    public EditorSettings Editor { get; init; } = new();
    public AppearanceSettings Appearance { get; init; } = new();
    public SavingSettings Saving { get; init; } = new();
    public UpdateSettings Updates { get; init; } = new();
}
