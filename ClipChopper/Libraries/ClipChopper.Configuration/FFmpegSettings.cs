using System;
using System.IO;
using System.Linq;
using Microsoft.Extensions.Configuration;

namespace ClipChopper.Configuration
{
    public sealed record FFmpegSettings(string UserFolder, string MachineFolder, Uri DownloadUrl, string TestedVersion)
    {
        public const string FileName = "ffmpeg.json";

        public static FFmpegSettings? Load(string directory)
        {
            try
            {
                using var configuration = new ConfigurationManager();
                configuration.AddJsonFile(Path.Combine(directory, FileName));
                var settings = configuration.Get<FFmpegSettings>();
                if (settings?.DownloadUrl is not { IsAbsoluteUri: true, Scheme: "https", UserInfo: "" } ||
                    !Version.TryParse(settings.TestedVersion, out _) ||
                    !IsSubfolder(settings.UserFolder) || !IsSubfolder(settings.MachineFolder))
                {
                    return null;
                }

                return settings;
            }
            catch (Exception error) when (error is InvalidDataException or InvalidOperationException or IOException or UnauthorizedAccessException)
            {
                return null;
            }
        }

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
