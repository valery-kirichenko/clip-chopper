using System;
using System.IO;
using ClipChopper.Domain;

namespace ClipChopper.Editing
{
    internal sealed record PlannedFile(string FullPath, VideoExtension Extension, string TemporaryPath, Func<int, string>? Candidate,
        PickedFile? Selection = null)
    {
        public static PlannedFile Picked(PickedFile file, VideoExtension extension, string token) =>
            new(file.Path, extension, Path.Combine(Path.GetDirectoryName(file.Path)!, token + extension.Suffix), null, file);

        public static PlannedFile Automatic(string folder, OutputName name, VideoExtension extension,
            DuplicateSuffix suffix, string token, string? other)
        {
            string CandidatePath(int number) => Path.Combine(folder, name.FileName(extension, suffix, number));
            var index = 0;
            string path;
            do
            {
                path = CandidatePath(index++);
            }
            while (File.Exists(path) || Directory.Exists(path) || string.Equals(path, other, StringComparison.OrdinalIgnoreCase));

            var next = index - 1;
            return new PlannedFile(path, extension, Path.Combine(folder, token + extension.Suffix),
                offset => CandidatePath(next + offset));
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
            var folder = pickedPath != null ? Path.GetDirectoryName(pickedPath) : settings.OutputFolder ?? source.File.DirectoryName;
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
            {
                throw new DirectoryNotFoundException("Choose an existing output folder in Advanced Save.");
            }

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

            var second = mode is SaveMode.TrimAndShare or SaveMode.ShareFromTrim
                ? Automatic(naming.ShareTemplate, VideoExtension.Mp4, secondToken, first.FullPath)
                : null;
            return new OutputPlan(first, second, fallback);
        }
    }
}
