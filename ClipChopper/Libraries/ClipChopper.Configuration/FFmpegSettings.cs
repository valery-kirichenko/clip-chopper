using System;
using System.IO;
using System.Linq;

namespace ClipChopper.Configuration
{
    public sealed record FFmpegSettings(string UserFolder, string MachineFolder, Uri DownloadUrl, string TestedVersion)
    {
        internal bool IsValid =>
            DownloadUrl is { IsAbsoluteUri: true, Scheme: "https", UserInfo: "" } &&
            Version.TryParse(TestedVersion, out _) &&
            IsSubfolder(UserFolder) && IsSubfolder(MachineFolder);

        private static bool IsSubfolder(string? path)
        {
            if (string.IsNullOrWhiteSpace(path) || Path.IsPathRooted(path))
            {
                return false;
            }

            var invalid = Path.GetInvalidFileNameChars();
            return path.Split('\\', '/').All(part =>
                part.Length > 0 && !part.EndsWith('.') && !part.EndsWith(' ') && part.IndexOfAny(invalid) < 0
            );
        }
    }
}
