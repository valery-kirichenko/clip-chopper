using System.ComponentModel.DataAnnotations;
using ClipChopper.Domain.Selection;

namespace ClipChopper.Configuration;

public sealed record AudioSettings([property: EnumDataType(typeof(AudioMode))] AudioMode Mode)
{
    public bool ApplyWhenCopyingVideo { get; init; }
}
