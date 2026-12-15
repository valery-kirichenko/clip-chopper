using System;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace ClipChopper.WinUIApp
{
    internal sealed record FFmpegSettings(string UserFolder, string MachineFolder, Uri DownloadUrl, string TestedVersion)
    {
        public const string FileName = "ffmpeg.json";

        public static FFmpegSettings? Load(string directory)
        {
            try
            {
                var json = File.ReadAllText(Path.Combine(directory, FileName));
                var settings = JsonSerializer.Deserialize<FFmpegSettings>(json);
                if (settings?.DownloadUrl is not { IsAbsoluteUri: true, Scheme: "https", UserInfo: "" } ||
                    !Version.TryParse(settings.TestedVersion, out _) ||
                    !IsSubfolder(settings.UserFolder) || !IsSubfolder(settings.MachineFolder))
                {
                    return null;
                }

                return settings;
            }
            catch (Exception error) when (error is JsonException or IOException or UnauthorizedAccessException)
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
