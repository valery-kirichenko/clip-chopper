namespace ClipChopper.Configuration.Binding;

// The generated binder needs setters for nested values. Bind text first to isolate conversion failures.
internal sealed class UserSettingsInput
{
    public FilesSettingsInput Files { get; set; } = new();
    public EditorSettingsInput Editor { get; set; } = new();
    public AppearanceSettingsInput Appearance { get; set; } = new();
    public SavingSettingsInput Saving { get; set; } = new();
    public UpdateSettingsInput Updates { get; set; } = new();
}
