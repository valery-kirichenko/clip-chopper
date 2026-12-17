using System.ComponentModel.DataAnnotations;
using ClipChopper.Domain;

namespace ClipChopper.Configuration
{
    public sealed record AudioSettings([property: EnumDataType(typeof(AudioMode))] AudioMode Mode);
}
