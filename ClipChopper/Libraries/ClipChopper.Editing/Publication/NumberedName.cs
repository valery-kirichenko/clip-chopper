using System.IO;
using ClipChopper.Domain.Media;
using ClipChopper.Domain.Output;

namespace ClipChopper.Editing.Publication;

internal sealed record NumberedName(string Folder, OutputName Name, VideoExtension Extension, DuplicateSuffix Suffix)
{
    public string PathAt(int index) => Path.Combine(Folder, Name.FileName(Extension, Suffix, index));
}
