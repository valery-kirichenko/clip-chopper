using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using ClipChopper.Domain.Media;

namespace ClipChopper.Domain.Output;

public sealed partial record OutputName(string Stem, bool UsedCreationTime)
{
    // ShadowPlay adds a counter after the seconds. OBS separates time fields with hyphens.
    private const string Timestamp = @"(?<![0-9])(?:[0-9]{4}\.[0-9]{2}\.[0-9]{2} - [0-9]{2}\.[0-9]{2}\.[0-9]{2}"
        + @"|[0-9]{4}-[0-9]{2}-[0-9]{2} [0-9]{2}-[0-9]{2}-[0-9]{2})(?![0-9])";
    private static readonly string[] Formats = ["yyyy.MM.dd - HH.mm.ss", "yyyy-MM-dd HH-mm-ss"];

    [GeneratedRegex(Timestamp, RegexOptions.RightToLeft)]
    private static partial Regex RecordingTimestamp();

    [GeneratedRegex("<[^<>]*>")]
    private static partial Regex Placeholder();

    [GeneratedRegex(@"[<>:""/\\|?*\x00-\x1f]")]
    private static partial Regex InvalidCharacter();

    [GeneratedRegex(@"^(CON|PRN|AUX|NUL|CONIN\$|CONOUT\$|(COM|LPT)[1-9¹²³]) *(\.|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ReservedDeviceName();

    public string Stem { get; } = Validate(Stem);

    public static OutputName Render(string template, string sourceName, DateTime creationTime)
    {
        if (string.IsNullOrWhiteSpace(template))
        {
            throw new ArgumentException("Enter a name template.");
        }
        if (string.IsNullOrWhiteSpace(sourceName))
        {
            throw new ArgumentException("Choose a source file.");
        }

        var source = Path.GetFileNameWithoutExtension(sourceName);
        var stamp = RecordingTimestamp().Match(source).Value;
        var known = DateTime.TryParseExact(stamp, Formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var start);
        var fallback = false;
        var stem = Placeholder().Replace(template, Expand);
        return new OutputName(stem, fallback);

        string Expand(Match match)
        {
            var token = match.Value[1..^1];
            if (token == "FILENAME")
            {
                return source;
            }
            const string prefix = "START:";
            if (!token.StartsWith(prefix, StringComparison.Ordinal))
            {
                throw new ArgumentException("Use only <FILENAME> or <START:format> as placeholders.");
            }

            var format = token[prefix.Length..];
            if (string.IsNullOrWhiteSpace(format))
            {
                throw new ArgumentException("Enter a time format such as <START:HHmm>.");
            }

            fallback = !known;
            try
            {
                return (known ? start : creationTime).ToString(format, CultureInfo.InvariantCulture);
            }
            catch (FormatException)
            {
                throw new ArgumentException("Invalid time format. Try <START:HHmm>.");
            }
        }
    }

    public string FileName(VideoExtension extension, DuplicateSuffix suffix) =>
        FileName(extension, suffix, index: 0);

    public string FileName(VideoExtension extension, DuplicateSuffix suffix, int index)
    {
        if (index < 0)
        {
            throw new ArgumentException("Use a nonnegative file number.");
        }

        var number = suffix switch
        {
            DuplicateSuffix.Parentheses => index == 0 ? string.Empty : $" ({index})",
            DuplicateSuffix.Underscore => index == 0 ? string.Empty : $"_{index}",
            _ => throw new ArgumentException("Choose a duplicate suffix."),
        };
        var name = Stem + number + extension.Suffix;
        if (name.Length > 255)
        {
            throw new ArgumentException("The file name exceeds 255 characters. Shorten the template.");
        }

        return name;
    }

    private static string Validate(string stem)
    {
        if (string.IsNullOrWhiteSpace(stem))
        {
            throw new ArgumentException("The template produced an empty name.");
        }
        if (InvalidCharacter().IsMatch(stem))
        {
            throw new ArgumentException("Remove invalid file name characters.");
        }
        if (ReservedDeviceName().IsMatch(stem))
        {
            throw new ArgumentException("Windows reserves this name. Choose another name.");
        }

        return stem;
    }
}
