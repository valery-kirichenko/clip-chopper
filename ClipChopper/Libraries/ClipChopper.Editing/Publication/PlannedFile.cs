using System;
using System.IO;
using ClipChopper.Domain.Media;
using ClipChopper.Domain.Output;

namespace ClipChopper.Editing.Publication;

internal sealed record PlannedFile(string FullPath, VideoExtension Extension, string TemporaryPath, PickedFile? Selection)
{
    private NumberedName? Numbering { get; init; }
    private int FirstIndex { get; init; }
    public bool UsedCreationTime => Numbering?.Name.UsedCreationTime == true;

    public string Candidate(int offset) => Numbering is { } numbering
        ? numbering.PathAt(FirstIndex + offset)
        : throw new InvalidOperationException("A picked file has no alternate name.");

    public static PlannedFile Picked(PickedFile file, VideoExtension extension, string token) =>
        new(file.Path, extension, Path.Combine(Path.GetDirectoryName(file.Path)!, token + extension.Suffix), file);

    public static PlannedFile Automatic(string folder, OutputName name, VideoExtension extension,
        DuplicateSuffix suffix, string token, string? other)
    {
        var numbering = new NumberedName(folder, name, extension, suffix);
        var index = -1;
        string path;
        do
        {
            path = numbering.PathAt(++index);
        }
        while (File.Exists(path) || Directory.Exists(path) || string.Equals(path, other, StringComparison.OrdinalIgnoreCase));

        return new PlannedFile(path, extension, Path.Combine(folder, token + extension.Suffix), Selection: null)
        {
            Numbering = numbering,
            FirstIndex = index,
        };
    }
}
