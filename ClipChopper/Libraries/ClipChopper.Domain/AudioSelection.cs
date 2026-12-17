using System.Collections.Generic;

namespace ClipChopper.Domain
{
    public enum AudioMode
    {
        Mix,
        Copy,
        Selected,
    }

    public sealed record AudioSelection(AudioMode Mode, IReadOnlyList<int> StreamIndices);
}
