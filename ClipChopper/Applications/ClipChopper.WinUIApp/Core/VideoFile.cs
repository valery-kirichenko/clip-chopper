using System.IO;
using ClipChopper.Domain;

namespace ClipChopper.WinUIApp
{
    internal sealed class VideoFile
    {
        private VideoFile(FileInfo file, VideoExtension extension)
        {
            File = file;
            Extension = extension;
        }

        public FileInfo File { get; }
        public VideoExtension Extension { get; }
        public string Name => File.Name;

        public static VideoFile? FromFile(FileInfo file)
        {
            return VideoExtension.FromSuffix(file.Extension) is { } extension
                ? new VideoFile(file, extension)
                : null;
        }
    }
}
