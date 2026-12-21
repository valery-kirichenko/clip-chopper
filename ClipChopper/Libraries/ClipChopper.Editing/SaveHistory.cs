using System;
using System.IO;
using System.Text.Json;
using ClipChopper.Configuration;

namespace ClipChopper.Editing;

internal static class SaveHistory
{
    private sealed record Entry(
        int ClipChopper,
        DateTime SavedAtUtc,
        string Source,
        TimeSpan Start,
        TimeSpan End,
        string Output,
        string Kind);

    public static string? Append(string folder, string source, EncodingRange range, string output, bool share)
    {
        try
        {
            var path = Path.Combine(folder, AppConstants.HistoryFileName);
            var entry = new Entry(
                ClipChopper: 2,
                DateTime.UtcNow,
                source,
                range.Start,
                range.Stop,
                Path.GetFullPath(output),
                share ? "share" : "trim"
            );
            var line = JsonSerializer.SerializeToUtf8Bytes(entry);
            if (File.Exists(path) && File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
            {
                return $"The video is safe. {AppConstants.HistoryFileName} points to another file.";
            }

            using var file = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read);
            if (file.Length != 0 && !CanAppend(file))
            {
                return $"The video is safe. Check {AppConstants.HistoryFileName} for another format or an incomplete last line.";
            }

            file.Seek(0, SeekOrigin.End);
            file.Write(line);
            file.WriteByte((byte)'\n');
            return null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return $"The video is safe. Make sure that you can write to {AppConstants.HistoryFileName} beside {SettingsFile.FileName}.";
        }
    }

    private static bool CanAppend(FileStream file)
    {
        // Check the format and the last line boundary without reading the whole history.
        ReadOnlySpan<byte> prefix = "{\"ClipChopper\":2,"u8;
        if (file.Length <= prefix.Length)
        {
            return false;
        }

        Span<byte> start = stackalloc byte[prefix.Length];
        file.ReadExactly(start);
        file.Seek(-1, SeekOrigin.End);
        return start.SequenceEqual(prefix) && file.ReadByte() == '\n';
    }
}
