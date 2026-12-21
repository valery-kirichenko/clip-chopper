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

    public async Task<AudioTrackNames> LoadAudioTracksAsync(Task<AudioTrackMetadata[]> read, IReadOnlyList<int?> streamIndices)
    {
        var version = Version;
        if (AudioTracks.Count > 0)
        {
            AudioTracks.Clear();
        }

        // The mix needs stream IDs immediately. Reading display names can take longer.
        for (var playerIndex = 0; playerIndex < streamIndices.Count; playerIndex++)
        {
            // Unsupported streams still occupy a slot in the player and metadata.
            if (streamIndices[playerIndex] is int streamIndex)
            {
                var name = TrackName(null, AudioTracks.Count + 1);
                AudioTracks.Add(new AudioTrack(playerIndex, streamIndex, name));
            }
        }

        var metadata = await read.ConfigureAwait(false);
        return new AudioTrackNames(this, version, metadata);
    }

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
                track.Name = TrackName(_metadata.ElementAtOrDefault(track.PlayerIndex), index + 1);
            }

            return true;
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
