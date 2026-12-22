using System;
using System.Linq;

namespace ClipChopper.Editing.Playback;

public sealed class AudioTrackNames
{
    private readonly ClipOpenState _clip;
    private readonly int _version;
    private readonly AudioTrackMetadata[] _metadata;

    internal AudioTrackNames(ClipOpenState clip, int version, AudioTrackMetadata[] metadata)
    {
        _clip = clip;
        _version = version;
        _metadata = metadata;
    }

    // Call on the thread that owns the bound tracks.
    public bool TryApply()
    {
        if (_version != _clip.Version)
        {
            return false;
        }

        for (var index = 0; index < _clip.AudioTracks.Count; index++)
        {
            var track = _clip.AudioTracks[index];
            track.Name = Label(_metadata.ElementAtOrDefault(track.PlayerIndex), index + 1);
        }

        return true;
    }

    internal static string Label(AudioTrackMetadata? track, int trackNumber)
    {
        const string prefix = "SoundHandle / ";
        var name = string.IsNullOrWhiteSpace(track?.Name) ? track?.Title : track.Name;
        if (string.IsNullOrWhiteSpace(name))
        {
            var suffix = string.IsNullOrWhiteSpace(track?.Language) ? string.Empty : $" ({track.Language})";
            return $"Audio Track {trackNumber}{suffix}";
        }

        return (name.StartsWith(prefix, StringComparison.Ordinal) ? name[prefix.Length..] : name).Trim();
    }
}
