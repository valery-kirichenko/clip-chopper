using System;
using System.Linq;
using System.Threading.Tasks;
using ClipChopper.Editing.Playback;
using MediaInfo.Analysis;

namespace ClipChopper.WinUIApp.Editor;

internal static class AudioMetadataReader
{
    public static async Task<AudioTrackMetadata[]> ReadAsync(string path)
    {
        var media = await MediaInfoAnalyzer.CreateDefault().AnalyzeAsync(path);
        return media.Success
            ? media.AudioStreams.Select(track => new AudioTrackMetadata(track.Name, track.Tags?.Title, track.Language)).ToArray()
            : Array.Empty<AudioTrackMetadata>();
    }
}
