using System.IO;
using ClipChopper.Domain;

namespace ClipChopper.Editing.Publication;

internal sealed record NumberedName(string Folder, OutputName Name, VideoExtension Extension, DuplicateSuffix Suffix)
{
    public string PathAt(int index) => Path.Combine(Folder, Name.FileName(Extension, Suffix, index));
}
