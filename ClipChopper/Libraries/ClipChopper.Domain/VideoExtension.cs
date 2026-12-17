using System;
using System.Collections.Generic;

namespace ClipChopper.Domain
{
    public readonly record struct VideoExtension
    {
        // The zero value represents MP4. A missing choice uses VideoExtension? instead.
        private readonly string? _suffix;

        private VideoExtension(string suffix) => _suffix = suffix;

        public static VideoExtension Mp4 => default;
        public static VideoExtension Mkv { get; } = new(".mkv");
        public static VideoExtension WebM { get; } = new(".webm");
        public static VideoExtension Mov { get; } = new(".mov");
        public static IReadOnlyList<VideoExtension> All { get; } = [Mp4, Mkv, WebM, Mov];

        public string Suffix => _suffix ?? ".mp4";
        public string Label => Suffix[1..].ToUpperInvariant();

        public static VideoExtension? FromSuffix(string? suffix)
        {
            foreach (var extension in All)
            {
                if (string.Equals(extension.Suffix, suffix, StringComparison.OrdinalIgnoreCase))
                {
                    return extension;
                }
            }

            return null;
        }
    }
}
