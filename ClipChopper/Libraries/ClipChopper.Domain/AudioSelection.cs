using System.Collections.Generic;

namespace ClipChopper.Domain;

public enum AudioMode
{
    Mix,
    Copy,
    Selected,
    MixSelected,
}

public sealed record AudioSelection(AudioMode Mode, IReadOnlyList<int> StreamIndices)
{
    public bool UsesSelection => Mode is AudioMode.Selected or AudioMode.MixSelected;
}
