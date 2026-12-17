using ClipChopper.Domain;
using ClipChopper.Editing;
using System;
using System.Threading.Tasks;

namespace ClipChopper.WinUIApp
{
    internal sealed class ClipOpenState
    {
        public VideoFile? Source { get; private set; }

        public int Version { get; private set; }

        public FragmentSelection? Range { get; private set; }

        public void Select(VideoFile? source)
        {
            Version++;
            Source = source;
            Range = null;
        }

        public FragmentSelection StartRange(long duration)
        {
            Range = new FragmentSelection(duration);
            return Range;
        }

        public async Task LoadAudioTracksAsync(Task<AudioTrackMetadata[]> metadata, Action<AudioTrackMetadata[]> showTracks)
        {
            var version = Version;
            var tracks = await metadata;
            if (version == Version)
            {
                showTracks(tracks);
            }
        }
    }
}
