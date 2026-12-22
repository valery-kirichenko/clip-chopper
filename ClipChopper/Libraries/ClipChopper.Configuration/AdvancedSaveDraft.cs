using System;
using ClipChopper.Domain;
using ClipChopper.Domain.Media;
using ClipChopper.Domain.Output;
using ClipChopper.Domain.Selection;

namespace ClipChopper.Configuration;

public sealed class AdvancedSaveDraft
{
    private readonly AdvancedSavePreferences _preferences;
    private AdvancedSaveSettings _draft;

    internal AdvancedSaveDraft(AdvancedSavePreferences preferences)
    {
        _preferences = preferences;
        var settings = preferences.Settings;
        _draft = settings with { Video = settings.Video with { } };
    }

    public AdvancedSaveSettings Settings => _draft with
    {
        Naming = _preferences.Settings.Naming,
        HistoryDirectory = _preferences.Settings.HistoryDirectory,
    };

    public event EventHandler? Changed;

    public void SetEncoder(VideoEncoder encoder) => SetVideo(_draft.Video.WithEncoder(encoder, _draft.Presets));

    public void SetVideo(VideoSettings video) => Update(_draft with { Video = video });

    public void SetAudio(AudioSelection audio) => Update(_draft with { Audio = audio });

    public void SetShare(ShareSettings share) => Update(_draft with { Share = share });

    public void SetOutputExtension(VideoExtension? extension) => Update(_draft with { OutputExtension = extension });

    public void SetShareExtension(VideoExtension extension) => Update(_draft with { ShareExtension = extension });

    public void SetOutputFolder(SaveFolder folder) => Update(_draft with { OutputFolder = folder });

    private void Update(AdvancedSaveSettings settings)
    {
        _draft = settings;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
