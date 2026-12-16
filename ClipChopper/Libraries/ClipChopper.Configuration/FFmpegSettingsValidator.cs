using System;
using System.IO;
using System.Linq;
using FluentValidation;

namespace ClipChopper.Configuration
{
    internal sealed class FFmpegSettingsValidator : AbstractValidator<FFmpegSettings>
    {
        public FFmpegSettingsValidator()
        {
            RuleFor(options => options.UserFolder).Must(IsSubfolder);
            RuleFor(options => options.MachineFolder).Must(IsSubfolder);
            RuleFor(options => options.ExistingFolder).Must(path => path == null || IsAbsoluteFolder(path));
            RuleFor(options => options.DownloadUrl)
                .Must(url => url is { IsAbsoluteUri: true, Scheme: "https", UserInfo: "" });
        }

        internal static bool IsAbsoluteFolder(string path)
        {
            return Path.IsPathFullyQualified(path) && path.IndexOfAny(Path.GetInvalidPathChars()) < 0;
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
