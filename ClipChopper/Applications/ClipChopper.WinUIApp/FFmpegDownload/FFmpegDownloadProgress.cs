using System;

namespace ClipChopper.WinUIApp
{
    internal sealed record FFmpegDownloadProgress(Version Version, long Received, long Total);
}
