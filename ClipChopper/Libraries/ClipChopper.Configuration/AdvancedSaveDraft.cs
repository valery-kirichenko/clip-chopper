using System;
using System.Collections.Generic;
using ClipChopper.Domain;

namespace ClipChopper.Configuration;

public sealed class AdvancedSaveDraft
{
    internal AdvancedSaveDraft(AdvancedSaveSettings settings)
    {
        Settings = settings with { Video = settings.Video with { } };
    }

    public AdvancedSaveSettings Settings { get; private set; }
    public string? NamingError => Settings.Naming.ValidationError();

    public event EventHandler? Changed;

    public void SetNaming(NamingSettings naming) => Update(Settings with { Naming = naming });

    public void SetEncoder(string encoder) => SetVideo(Settings.Video.WithEncoder(encoder, Settings.Presets));

    public void SetVideo(VideoSettings video) => Update(Settings with { Video = video });

    public void SetAudioMode(AudioMode mode) => Update(Settings with { Audio = Settings.Audio with { Mode = mode } });

    public void SelectTracks(IReadOnlyList<int> streamIndices) =>
        Update(Settings with { Audio = Settings.Audio with { StreamIndices = streamIndices } });

    public void SetShare(ShareSettings share) => Update(Settings with { Share = share });

    public void SetOutputExtension(VideoExtension? extension) => Update(Settings with { OutputExtension = extension });

    public void SetOutputFolder(string? folder) => Update(Settings with { OutputFolder = folder });

    private void Update(AdvancedSaveSettings settings)
    {
        Settings = settings;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
