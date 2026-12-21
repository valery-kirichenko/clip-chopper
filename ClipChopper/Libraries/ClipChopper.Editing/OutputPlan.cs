using System;
using System.IO;
using ClipChopper.Domain;

namespace ClipChopper.Editing;

internal sealed record NumberedName(string Folder, OutputName Name, VideoExtension Extension, DuplicateSuffix Suffix)
{
    public string PathAt(int index) => Path.Combine(Folder, Name.FileName(Extension, Suffix, index));
}

internal sealed record PlannedFile(string FullPath, VideoExtension Extension, string TemporaryPath, PickedFile? Selection = null)
{
    private NumberedName? Numbering { get; init; }
    private int FirstIndex { get; init; }
    public string? FolderToCreate { get; init; }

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

        return new PlannedFile(path, extension, Path.Combine(folder, token + extension.Suffix))
        {
            Numbering = numbering,
            FirstIndex = index,
        };
    }
}

internal sealed record OutputPlan(PlannedFile First, PlannedFile? Second, bool UsedCreationTime)
{
    public static OutputPlan Create(VideoFile source, AdvancedSaveSettings settings, SaveMode mode,
        PickedFile? selection, string firstToken, string secondToken)
    {
        var naming = settings.Naming;
        if (naming.ValidationError() is { } error)
        {
            throw new ArgumentException(error);
        }

        var shareOnly = mode == SaveMode.ShareOnly;
        var trimType = settings.OutputExtension ?? source.Extension;
        var pickedPath = selection?.Path;
        var folder = pickedPath != null
            ? Path.GetDirectoryName(pickedPath) ?? throw new DirectoryNotFoundException("Choose a file in an existing folder.")
            : settings.OutputFolder?.Resolve(source.File.DirectoryName)
                ?? throw new InvalidOperationException("The saved folder is invalid. Choose another folder in Advanced Save.");
        var createFolder = !Directory.Exists(folder);
        if (createFolder && !CanCreateClips())
        {
            throw new DirectoryNotFoundException($"The save folder is unavailable: {folder}. Choose another folder in Advanced Save.");
        }

        bool CanCreateClips() =>
            pickedPath == null && settings.OutputFolder is { CreatesClips: true } && !File.Exists(folder) &&
            Directory.Exists(Path.GetDirectoryName(folder));

        var fallback = false;
        PlannedFile Automatic(string template, VideoExtension type, string token, string? other = null)
        {
            var name = OutputName.Render(template, source.Name, source.File.CreationTime);
            fallback |= name.UsedCreationTime;
            return PlannedFile.Automatic(folder, name, type, naming.Suffix, token, other);
        }

        PlannedFile first;
        if (selection == null)
        {
            first = shareOnly
                ? Automatic(naming.ShareTemplate, VideoExtension.Mp4, firstToken)
                : Automatic(naming.TrimTemplate, trimType, firstToken);
        }
        else
        {
            var extension = VideoExtension.FromSuffix(Path.GetExtension(selection.Path))
                ?? throw new InvalidOperationException("Choose a supported video file type.");
            if (shareOnly && extension != VideoExtension.Mp4)
            {
                throw new InvalidOperationException("Choose an MP4 file for the compressed video.");
            }

            if (selection.IsSource(source.File.FullName))
            {
                throw new InvalidOperationException("Choose a different file from the source recording.");
            }

            var pickedName = new OutputName(Path.GetFileNameWithoutExtension(selection.Path), false);
            pickedName.FileName(extension, naming.Suffix);
            first = PlannedFile.Picked(selection, extension, firstToken);
        }

        if (createFolder)
        {
            first = first with { FolderToCreate = folder };
        }

        var second = mode == SaveMode.TrimAndShare
            ? Automatic(naming.ShareTemplate, VideoExtension.Mp4, secondToken, first.FullPath)
            : null;
        return new OutputPlan(first, second, fallback);
    }
}
