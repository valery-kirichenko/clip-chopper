using System;

namespace ClipChopper.Domain
{
    public enum DuplicateSuffix
    {
        Unknown = -1,
        Parentheses,
        Underscore,
    }

    public sealed record NamingSettings(string TrimTemplate, string ShareTemplate, DuplicateSuffix Suffix)
    {
        public string? ValidationError()
        {
            if (Suffix is not (DuplicateSuffix.Parentheses or DuplicateSuffix.Underscore))
            {
                return "Choose a duplicate suffix.";
            }

            // The editor can open without a clip. Save checks the actual names and extensions.
            return Check(TrimTemplate, "Trim") ?? Check(ShareTemplate, "Compressed");

            string? Check(string template, string output)
            {
                try
                {
                    OutputName.Render(template, "clip.mp4", DateTime.UnixEpoch.ToLocalTime()).FileName(VideoExtension.Mp4, Suffix);
                    return null;
                }
                catch (ArgumentException error)
                {
                    return $"{output} name is invalid. {error.Message}";
                }
            }
        }
    }
}
