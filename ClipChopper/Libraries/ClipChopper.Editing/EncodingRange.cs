using System;
using ClipChopper.Domain.Selection;

namespace ClipChopper.Editing;

public readonly record struct EncodingRange(TimeSpan Start, TimeSpan Stop, TimeSpan Duration)
{
    public static EncodingRange FromSelection(FragmentSelection selection) => new(
        TimeSpan.FromTicks(selection.Start), TimeSpan.FromTicks(selection.Stop), TimeSpan.FromTicks(selection.Duration));
}
