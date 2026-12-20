using System.Collections.Generic;
using ClipChopper.Domain;

namespace ClipChopper.Configuration;

public sealed class AdvancedSavePreferences
{
    private readonly SettingsFile _file;
    private bool _unsavedShare;
    private bool _unsavedDestination;
    private bool _unsavedHistory;
    private NamingSettings _savedNaming;
    private bool _unsavedNaming;

    public AdvancedSavePreferences(AppSettings app, SettingsFile file)
    {
        _file = file;
        _savedNaming = app.NamingSettings;
        Settings = CreateSettings(app);
    }

    private AdvancedSaveSettings CreateSettings(AppSettings app)
    {
        return new AdvancedSaveSettings
        {
            OutputExtension = app.UserSettings.Saving.OutputExtension,
            OutputFolder = app.UserSettings.Saving.OutputFolder,
            HistoryDirectory = app.UserSettings.Saving.SaveHistoryEnabled ? _file.SettingsDirectory : null,
            Video = app.VideoSettings,
            Presets = app.VideoPresets,
            Audio = new AudioSelection(app.AudioSettings.Mode, []),
            Share = app.ShareSettings,
            Naming = app.NamingSettings,
        };
    }

    public AdvancedSaveSettings Settings { get; private set; }
    public bool HasUnsavedVideo { get; private set; }
    public bool HasUnsavedAudio { get; private set; }
    public bool HasUnsavedOutput => _unsavedShare || _unsavedDestination || _unsavedNaming || _unsavedHistory;
    public string? NamingError => Settings.Naming.ValidationError();

    public UserSettings? TryResetPreferences()
    {
        var defaults = new SettingsFile(null).Load(elevated: false);
        if (!_file.TryResetPreferences())
        {
            return null;
        }

        var tracks = Settings.Audio.StreamIndices;
        Settings = CreateSettings(defaults);
        SelectTracks(tracks);
        _savedNaming = Settings.Naming;
        HasUnsavedVideo = HasUnsavedAudio = false;
        _unsavedShare = _unsavedDestination = _unsavedNaming = _unsavedHistory = false;
        return defaults.UserSettings;
    }

    // Save and preview must see the current text even while the user is still editing it.
    public void SetNaming(NamingSettings naming)
    {
        Settings = Settings with { Naming = naming };
    }

    public void SaveNaming()
    {
        var naming = Settings.Naming;
        if (naming == _savedNaming)
        {
            _unsavedNaming = false;
            return;
        }

        if (NamingError == null)
        {
            _unsavedNaming = !_file.TrySaveNaming(naming);
            if (!_unsavedNaming)
            {
                _savedNaming = naming;
            }
        }
    }

    public void SetEncoder(string encoder)
    {
        SetVideo(Settings.Video.WithEncoder(encoder, Settings.Presets));
    }

    public void SetVideo(VideoSettings video)
    {
        if (video != Settings.Video || HasUnsavedVideo)
        {
            Settings = Settings with { Video = video };
            HasUnsavedVideo = !_file.TrySaveVideo(video);
        }
    }

    public void SetAudioMode(AudioMode mode)
    {
        Settings = Settings with { Audio = Settings.Audio with { Mode = mode } };
        HasUnsavedAudio = !_file.TrySaveAudio(mode);
    }

    public void SelectTracks(IReadOnlyList<int> streamIndices)
    {
        // Track indices belong to one recording. Only the audio mode survives a restart.
        Settings = Settings with { Audio = Settings.Audio with { StreamIndices = streamIndices } };
    }

    public void SetShare(ShareSettings share)
    {
        if (share != Settings.Share || _unsavedShare)
        {
            Settings = Settings with { Share = share };
            _unsavedShare = !_file.TrySaveShare(share);
        }
    }

    public void SetHistoryEnabled(bool enabled)
    {
        Settings = Settings with { HistoryDirectory = enabled ? _file.SettingsDirectory : null };
        _unsavedHistory = !_file.TrySaveHistoryEnabled(enabled);
    }

    public void SetOutputExtension(VideoExtension? extension)
    {
        if (extension != Settings.OutputExtension)
        {
            Settings = Settings with { OutputExtension = extension };
            SaveOutput();
        }
    }

    public void SetOutputFolder(string? folder)
    {
        Settings = Settings with { OutputFolder = folder };
        SaveOutput();
    }

    private void SaveOutput()
    {
        _unsavedDestination = !_file.TrySaveOutput(Settings.OutputExtension, Settings.OutputFolder);
    }
}
