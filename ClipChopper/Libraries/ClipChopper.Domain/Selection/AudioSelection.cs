using System.Collections.Generic;
using System.Linq;

namespace ClipChopper.Domain.Selection;

public enum AudioMode
{
    Mix,
    Copy,
    Selected,
}

// A mix uses all tracks until the user picks a subset. An explicit empty list means silence.
public sealed record AudioSelection(AudioMode Mode, IReadOnlyList<int>? StreamIndices)
{
    public static AudioSelection ForProfile(AudioMode mode) => new(mode, mode == AudioMode.Selected ? [] : null);

    public bool MatchesTracks(IReadOnlyCollection<int> available) => Mode switch
    {
        AudioMode.Copy => true,
        AudioMode.Selected or AudioMode.Mix =>
            StreamIndices == null || StreamIndices.All(index => index >= 0 && available.Contains(index)),
        _ => false,
    };

    public bool Includes(int index) => Mode == AudioMode.Copy || (StreamIndices?.Contains(index) ?? Mode == AudioMode.Mix);
}
