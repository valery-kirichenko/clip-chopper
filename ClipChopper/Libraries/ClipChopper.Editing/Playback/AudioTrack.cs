using System.ComponentModel;

namespace ClipChopper.Editing.Playback;

public sealed record AudioTrackMetadata(string? Name, string? Title, string? Language);

public sealed class AudioTrack(int playerIndex, int streamIndex, string name) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public int PlayerIndex { get; } = playerIndex;
    public int StreamIndex { get; } = streamIndex;
    public string Name
    {
        get;
        internal set
        {
            if (field != value)
            {
                field = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Name)));
            }
        }
    } = name;
}
