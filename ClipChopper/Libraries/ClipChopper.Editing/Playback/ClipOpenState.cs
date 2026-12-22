using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using ClipChopper.Domain.Selection;

namespace ClipChopper.Editing.Playback;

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
                var name = AudioTrackNames.Label(null, AudioTracks.Count + 1);
                AudioTracks.Add(new AudioTrack(playerIndex, streamIndex, name));
            }
        }

        var metadata = await read.ConfigureAwait(false);
        return new AudioTrackNames(this, version, metadata);
    }
}
