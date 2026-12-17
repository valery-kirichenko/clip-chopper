using System;

namespace ClipChopper.FFmpegSetup
{
    public sealed record FFmpegDownloadProgress(Version Version, long Received, long Total);
}
