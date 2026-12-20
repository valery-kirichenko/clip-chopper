namespace ClipChopper.Editing;

public sealed record AudioTrackMetadata(string? Name, string? Title, string? Language);

public sealed class AudioTrack(int playerIndex, int streamIndex, string name)
{
    public int PlayerIndex { get; } = playerIndex;
    public int StreamIndex { get; } = streamIndex;
    public string Name { get; } = name;
}
