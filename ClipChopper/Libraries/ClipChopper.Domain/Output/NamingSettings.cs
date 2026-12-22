using System;
using ClipChopper.Domain.Media;

namespace ClipChopper.Domain.Output;

public enum DuplicateSuffix
{
    Unknown = -1,
    Parentheses,
    Underscore,
}

public sealed record NameExamples(string Trim, string Share, string? Error);

public sealed record NamingSettings(string TrimTemplate, string ShareTemplate, DuplicateSuffix Suffix)
{
    public string? ValidationError() => Examples(VideoExtension.Mp4, VideoExtension.Mp4).Error;

    public NameExamples Examples(VideoExtension trimType, VideoExtension shareType)
    {
        if (Suffix is not (DuplicateSuffix.Parentheses or DuplicateSuffix.Underscore))
        {
            return new NameExamples(string.Empty, string.Empty, "Choose a duplicate suffix.");
        }

        // The editor can open without a clip. Save checks the actual names and extensions.
        const string source = "clip.mp4";
        var creationTime = new DateTime(2026, 12, 17, 21, 16, 18, DateTimeKind.Local);
        var output = "Trim";
        try
        {
            var trim = OutputName.Render(TrimTemplate, source, creationTime).FileName(trimType, Suffix);
            output = "Compressed";
            var share = OutputName.Render(ShareTemplate, source, creationTime).FileName(shareType, Suffix);
            return new NameExamples(trim, share, null);
        }
        catch (ArgumentException error)
        {
            return new NameExamples(string.Empty, string.Empty, $"{output} name is invalid. {error.Message}");
        }
    }
}
