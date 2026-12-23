using System;
using System.Collections.Generic;
using System.Globalization;
using ClipChopper.Domain;
using ClipChopper.Domain.Media;
using ClipChopper.Domain.Output;
using ClipChopper.Domain.Selection;

namespace ClipChopper.Configuration;

public sealed class AdvancedSaveDraft
{
    private readonly AdvancedSavePreferences _preferences;
    private AdvancedSaveSettings _draft;
    private bool _hasOutputChoice;

    internal AdvancedSaveDraft(AdvancedSavePreferences preferences)
    {
        _preferences = preferences;
        var settings = preferences.Settings;
        _draft = settings with { Video = settings.Video with { } };
        _hasOutputChoice = settings.ApplyAudioWhenCopyingVideo;
    }

    public AdvancedSaveSettings Settings => _draft with
    {
        TargetMegabytes = _draft.Video.Reencode ? _draft.TargetMegabytes : null,
        Naming = _preferences.Settings.Naming,
        HistoryDirectory = _preferences.Settings.HistoryDirectory,
    };

    public event EventHandler? Changed;

    public void SetEncoder(VideoEncoder encoder) => SetVideo(_draft.Video.WithEncoder(encoder, _draft.Presets));

    public void SetVideo(VideoSettings video) => Update(_draft with { Video = video });

    public void SetTargetSize(string? text)
    {
        // Only bitrate mode clears the target. An unfinished edit must not fall back to bitrate.
        decimal? limit = null;
        if (text != null)
        {
            var input = text.Trim().Replace(',', '.');
            limit = decimal.TryParse(input, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value)
                ? value
                : 0;
        }
        Update(_draft with { TargetMegabytes = limit });
    }

    public AudioMode ActiveAudioMode => _draft.Mode == SaveMode.Trim ? AudioMode.Copy : _draft.Audio.Mode;

    public void LoadAudioTracks(IEnumerable<int> streamIndices) =>
        Update(_draft with { Audio = WithTracks(streamIndices) });

    public void SetAudioMode(AudioMode mode)
    {
        if (mode != ActiveAudioMode)
        {
            ApplyAudioEdit(_draft.Audio with { Mode = mode });
        }
    }

    public void SelectAudioTracks(IEnumerable<int> streamIndices)
    {
        if (ActiveAudioMode != AudioMode.Copy)
        {
            ApplyAudioEdit(WithTracks(streamIndices));
        }
    }

    public void SetShare(ShareSettings share)
    {
        _hasOutputChoice = true;
        Update(_draft with { Share = share });
    }

    public void SetOutputExtension(VideoExtension? extension) => Update(_draft with { OutputExtension = extension });

    public void SetShareExtension(VideoExtension extension) => Update(_draft with { ShareExtension = extension });

    public void SetTrimName(string? stem) =>
        Update(_draft with { TrimName = EditedName(stem) });

    public void SetShareName(string? stem) =>
        Update(_draft with { ShareName = EditedName(stem) });

    public void SetOutputFolder(SaveFolder folder) => Update(_draft with { OutputFolder = folder });

    private static OutputName? EditedName(string? stem)
    {
        if (stem == null)
        {
            return null;
        }
        if (string.IsNullOrWhiteSpace(stem))
        {
            throw new ArgumentException("Enter a file name.");
        }
        if (stem.EndsWith('.') || stem.EndsWith(' '))
        {
            throw new ArgumentException("Remove the trailing period or space.");
        }
        return new OutputName(stem, false);
    }

    private AudioSelection WithTracks(IEnumerable<int> indices)
    {
        int[] snapshot = [.. indices];
        // Use the same empty selection as a silent saved profile.
        return _draft.Audio with { StreamIndices = snapshot.Length == 0 ? Array.Empty<int>() : Array.AsReadOnly(snapshot) };
    }

    private void ApplyAudioEdit(AudioSelection audio) => Update(_draft with
    {
        Audio = audio,
        ApplyAudioWhenCopyingVideo = audio.Mode != AudioMode.Copy,
    });

    private void Update(AdvancedSaveSettings settings)
    {
        // Keep a dormant compression profile from adding an extra file with the excluded audio.
        if (!settings.Video.Reencode && settings.Mode != SaveMode.Trim && !_hasOutputChoice)
        {
            settings = settings with { Share = new ShareSettings(SeparateFile: false) };
            _hasOutputChoice = true;
        }
        _draft = settings;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
