using System;
using System.IO;
using ClipChopper.Domain;
using ClipChopper.Domain.Media;
using ClipChopper.Domain.Output;

namespace ClipChopper.Editing.Publication;

internal sealed record OutputPlan(PlannedFile First, PlannedFile? Second, bool UsedCreationTime)
{
    public string? FolderToCreate { get; private init; }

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

        var fallback = false;
        PlannedFile Automatic(string template, VideoExtension type, string token, string? other)
        {
            var name = OutputName.Render(template, source.Name, source.File.CreationTime);
            fallback |= name.UsedCreationTime;
            return PlannedFile.Automatic(folder, name, type, naming.Suffix, token, other);
        }

        PlannedFile first;
        if (selection == null)
        {
            first = shareOnly
                ? Automatic(naming.ShareTemplate, settings.ShareExtension, firstToken, other: null)
                : Automatic(naming.TrimTemplate, trimType, firstToken, other: null);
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

        var second = mode == SaveMode.TrimAndShare
            ? Automatic(naming.ShareTemplate, settings.ShareExtension, secondToken, first.FullPath)
            : null;
        return new OutputPlan(first, second, fallback) { FolderToCreate = folderToCreate };
    }
}
