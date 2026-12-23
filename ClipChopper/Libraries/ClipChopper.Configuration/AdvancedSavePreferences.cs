using System;
using ClipChopper.Domain;
using ClipChopper.Domain.Output;
using ClipChopper.Domain.Selection;

namespace ClipChopper.Configuration;

public sealed class AdvancedSavePreferences
{
    private readonly SettingsFile _file;

    public RecentSaveFolders RecentFolders { get; private set; } = new();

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
            ApplyAudioWhenCopyingVideo = app.AudioSettings.ApplyWhenCopyingVideo,
            Share = app.ShareSettings,
            Naming = app.NamingSettings,
        };
    }

    public AdvancedSaveSettings Settings { get; private set; }
    public event Action? ProfileSaved;
    public event Action? SavingChanged;

    public AdvancedSaveDraft CreateDraft() => new(this);

    public bool TrySaveAsDefault(AdvancedSaveDraft draft)
    {
        var settings = draft.Settings;
        if (settings.TargetMegabytes != null || settings.EncoderError != null || !_file.TrySaveProfile(settings))
        {
            return false;
        }

        Settings = Settings with
        {
            Video = settings.Video with { },
            Audio = AudioSelection.ForProfile(settings.Audio.Mode),
            ApplyAudioWhenCopyingVideo = settings.ApplyAudioWhenCopyingVideo,
            Share = settings.Share,
            OutputFolder = settings.OutputFolder,
            OutputExtension = settings.OutputExtension,
            ShareExtension = settings.ShareExtension,
        };
        ProfileSaved?.Invoke();
        return true;
    }

    public UserSettings? TryResetPreferences()
    {
        var defaults = new SettingsFile(null).Load(elevated: false);
        if (!_file.TryResetPreferences())
        {
            return null;
        }

        RecentFolders = new RecentSaveFolders();
        Settings = CreateSettings(defaults);
        return defaults.UserSettings;
    }

    public bool TrySaveNaming(NamingSettings naming)
    {
        if (!_file.TrySaveNaming(naming))
        {
            return false;
        }

        Settings = Settings with { Naming = naming };
        SavingChanged?.Invoke();
        return true;
    }

    public bool TrySetHistoryEnabled(bool enabled)
    {
        if (!_file.TrySaveHistoryEnabled(enabled))
        {
            return false;
        }

        Settings = Settings with { HistoryDirectory = enabled ? _file.SettingsDirectory : null };
        SavingChanged?.Invoke();
        return true;
    }
}
