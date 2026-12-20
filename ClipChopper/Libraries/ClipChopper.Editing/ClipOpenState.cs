using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using ClipChopper.Domain;

namespace ClipChopper.Editing;

public sealed class ClipOpenState
{
    public VideoFile? Source { get; private set; }

    public int Version { get; private set; }

    public FragmentSelection? Range { get; private set; }

    public ObservableCollection<AudioTrack> AudioTracks { get; } = new();

    public void Select(VideoFile? source)
    {
        Version++;
        Source = source;
        Range = null;
        AudioTracks.Clear();
    }

    public FragmentSelection StartRange(long duration)
    {
        Range = new FragmentSelection(duration);
        return Range;
    }

    public async Task LoadAudioTracksAsync(Task<AudioTrackMetadata[]> read, IReadOnlyList<int?> streamIndices)
    {
        var version = Version;
        var metadata = await read;
        if (version != Version)
        {
            return;
        }

        if (AudioTracks.Count > 0)
        {
            AudioTracks.Clear();
        }

        for (var playerIndex = 0; playerIndex < streamIndices.Count; playerIndex++)
        {
            // Unsupported streams still occupy a slot in the player and metadata.
            if (streamIndices[playerIndex] is int streamIndex)
            {
                var name = TrackName(metadata.ElementAtOrDefault(playerIndex), AudioTracks.Count + 1);
                AudioTracks.Add(new AudioTrack(playerIndex, streamIndex, name));
            }
        }
    }

    private static string TrackName(AudioTrackMetadata? track, int trackNumber)
    {
        const string prefix = "SoundHandle / ";
        var name = string.IsNullOrWhiteSpace(track?.Name) ? track?.Title : track.Name;
        if (string.IsNullOrWhiteSpace(name))
        {
            var suffix = string.IsNullOrWhiteSpace(track?.Language) ? "" : $" ({track.Language})";
            return $"Audio Track {trackNumber}{suffix}";
        }

        return (name.StartsWith(prefix, StringComparison.Ordinal) ? name[prefix.Length..] : name).Trim();
    }
}
