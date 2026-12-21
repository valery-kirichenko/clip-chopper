using ClipChopper.Domain;

namespace ClipChopper.Configuration;

public sealed class AdvancedSavePreferences
{
    private readonly SettingsFile _file;

    public AdvancedSavePreferences(AppSettings app, SettingsFile file)
    {
        _file = file;
        Settings = CreateSettings(app);
    }

    private AdvancedSaveSettings CreateSettings(AppSettings app)
    {
        return new AdvancedSaveSettings
        {
            OutputExtension = app.UserSettings.Saving.OutputExtension,
            ShareExtension = app.UserSettings.Saving.ShareExtension,
            OutputFolder = app.UserSettings.Saving.OutputFolder,
            HistoryDirectory = app.UserSettings.Saving.SaveHistoryEnabled ? _file.SettingsDirectory : null,
            Video = app.VideoSettings,
            Presets = app.VideoPresets,
            Audio = AudioSelection.ForProfile(app.AudioSettings.Mode),
            Share = app.ShareSettings,
            Naming = app.NamingSettings,
        };
    }

    public AdvancedSaveSettings Settings { get; private set; }
    public bool HasUnsavedOutput { get; private set; }

    public AdvancedSaveDraft CreateDraft() => new(Settings);

    public bool TrySaveAsDefault(AdvancedSaveDraft draft)
    {
        var settings = draft.Settings;
        if (settings.EncoderError != null || !_file.TrySaveProfile(settings))
        {
            return false;
        }

        Settings = settings with
        {
            Video = settings.Video with { },
            Audio = AudioSelection.ForProfile(settings.Audio.Mode),
            HistoryDirectory = Settings.HistoryDirectory,
        };
        return true;
    }

    public UserSettings? TryResetPreferences()
    {
        var defaults = new SettingsFile(null).Load(elevated: false);
        if (!_file.TryResetPreferences())
        {
            return null;
        }

        Settings = CreateSettings(defaults);
        HasUnsavedOutput = false;
        return defaults.UserSettings;
    }

    public void SetHistoryEnabled(bool enabled)
    {
        Settings = Settings with { HistoryDirectory = enabled ? _file.SettingsDirectory : null };
        HasUnsavedOutput = !_file.TrySaveHistoryEnabled(enabled);
    }
}
