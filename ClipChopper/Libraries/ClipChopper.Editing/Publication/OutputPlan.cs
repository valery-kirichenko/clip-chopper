using System;
using System.IO;
using ClipChopper.Domain;
using ClipChopper.Domain.Media;
using ClipChopper.Domain.Output;

namespace ClipChopper.Editing.Publication;

internal sealed record OutputPlan(PlannedFile First, VideoFile Source, string Folder, string SecondToken)
{
    public string? FolderToCreate { get; private init; }

    public PlannedFile MainFile(AdvancedSaveSettings settings) =>
        settings.Mode == SaveMode.ShareOnly
            ? First
            : PlannedFile.Automatic(Folder, settings.ResolveShareName(Source.File), settings.ShareExtension,
                settings.Naming.Suffix, SecondToken, First.FullPath);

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
        string? folderToCreate = null;
        if (!Directory.Exists(folder))
        {
            if (pickedPath != null || settings.OutputFolder is not { CreatesClips: true } ||
                File.Exists(folder) || !Directory.Exists(Path.GetDirectoryName(folder)))
            {
                throw new DirectoryNotFoundException($"The save folder is unavailable: {folder}. Choose another folder in Advanced Save.");
            }
            folderToCreate = folder;
        }

        PlannedFile first;
        if (selection == null)
        {
            var name = shareOnly ? settings.ResolveShareName(source.File) : settings.ResolveTrimName(source.File);
            var type = shareOnly ? settings.ShareExtension : trimType;
            first = PlannedFile.Automatic(folder, name, type, naming.Suffix, firstToken, other: null);
        }
        else
        {
            var extension = VideoExtension.FromSuffix(Path.GetExtension(selection.Path))
                ?? throw new InvalidOperationException("Choose a supported video file type.");
            if (selection.IsSource(source.File.FullName))
            {
                throw new InvalidOperationException("Choose a different file from the source recording.");
            }

            var pickedName = new OutputName(Path.GetFileNameWithoutExtension(selection.Path), false);
            pickedName.FileName(extension, naming.Suffix);
            first = PlannedFile.Picked(selection, extension, firstToken);
        }

        return new OutputPlan(first, source, folder, secondToken) { FolderToCreate = folderToCreate };
    }
}
