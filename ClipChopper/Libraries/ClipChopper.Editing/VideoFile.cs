using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ClipChopper.Configuration;
using ClipChopper.Domain.Media;
using ClipChopper.Editing.Planning;
using FFMpegCore;

namespace ClipChopper.Editing;

public sealed class VideoFile
{
    private VideoFile(FileInfo file, VideoExtension extension)
    {
        File = file;
        Extension = extension;
    }

    public FileInfo File { get; }
    public VideoExtension Extension { get; }
    public string Name => File.Name;

    public Task<RecordingOutputs> ReadOutputsAsync()
    {
        // The probe can finish after the editor has shut down its dispatcher.
        return Task.Run(async () =>
        {
            var media = await FFProbe.AnalyseAsync(File.FullName).ConfigureAwait(false);
            return new RecordingOutputs(media, Extension);
        });
    }

    public static IEnumerable<VideoFile> InFolder(DirectoryInfo folder, SortAttributeEnum sort, SortKindEnum order)
    {
        var files = folder.EnumerateFiles().Select(FromFile).OfType<VideoFile>();
        return Sort(files, sort, order);
    }

    public static IEnumerable<VideoFile> Sort(IEnumerable<VideoFile> files, SortAttributeEnum sort, SortKindEnum order)
    {
        var descending = order == SortKindEnum.Descending;
        return sort switch
        {
            SortAttributeEnum.Name => descending
                ? files.OrderByDescending(video => video.Name, StringComparer.Ordinal)
                : files.OrderBy(video => video.Name, StringComparer.Ordinal),
            SortAttributeEnum.Date => descending
                ? files.OrderByDescending(video => video.File.LastWriteTime)
                : files.OrderBy(video => video.File.LastWriteTime),
            SortAttributeEnum.Size => descending
                ? files.OrderByDescending(video => video.File.Length)
                : files.OrderBy(video => video.File.Length),
            _ => throw new ArgumentOutOfRangeException(nameof(sort)),
        };
    }

    public static VideoFile? FromFile(FileInfo file)
    {
        return VideoExtension.FromSuffix(file.Extension) is { } extension
            ? new VideoFile(file, extension)
            : null;
    }
}
