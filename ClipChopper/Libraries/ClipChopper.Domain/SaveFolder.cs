using System;
using System.IO;

namespace ClipChopper.Domain;

/// <summary>The default value selects the source directory. A missing result from FromSetting means invalid input.</summary>
public readonly record struct SaveFolder
{
    private SaveFolder(string path) => Value = path;

    public string? Value { get; }
    public static SaveFolder Source => default;

    public static SaveFolder FromPath(string path) => TryPath(path)
        ?? throw new ArgumentException("Choose an absolute save folder.", nameof(path));

    public static SaveFolder? FromSetting(string? value) => value == null ? Source : TryPath(value);

    private static SaveFolder? TryPath(string path) =>
        Path.IsPathFullyQualified(path) && path.IndexOfAny(Path.GetInvalidPathChars()) < 0
            ? new SaveFolder(Path.TrimEndingDirectorySeparator(path))
            : null;

    public string? Resolve(string? sourceFolder) => Value ?? sourceFolder;
}
