using System;
using System.IO;

namespace ClipChopper.Domain.Output;

/// <summary>The default value selects the source directory. A missing result from FromSetting means invalid input.</summary>
public readonly record struct SaveFolder
{
    private SaveFolder(string pathOrToken) => Value = pathOrToken;

    public string? Value { get; }
    public static SaveFolder Source => default;
    public static SaveFolder SourceClips { get; } = new(nameof(SourceClips));
    public static SaveFolder Videos { get; } = new(nameof(Videos));
    public static SaveFolder VideosClips { get; } = new(nameof(VideosClips));
    public static SaveFolder Desktop { get; } = new(nameof(Desktop));

    public bool CreatesClips => this == SourceClips || this == VideosClips;

    public static SaveFolder FromPath(string path) => TryPath(path)
        ?? throw new ArgumentException("Choose an absolute save folder.", nameof(path));

    public static SaveFolder? FromSetting(string? value) => value switch
    {
        null => Source,
        nameof(SourceClips) => SourceClips,
        nameof(Videos) => Videos,
        nameof(VideosClips) => VideosClips,
        nameof(Desktop) => Desktop,
        _ => TryPath(value),
    };

    private static SaveFolder? TryPath(string path) =>
        Path.IsPathFullyQualified(path) && path.IndexOfAny(Path.GetInvalidPathChars()) < 0
            ? new SaveFolder(Path.TrimEndingDirectorySeparator(path))
            : null;

    public string Resolve(string? sourceFolder)
    {
        var parent = Value switch
        {
            null or nameof(SourceClips) => sourceFolder,
            nameof(Videos) or nameof(VideosClips) => Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
            nameof(Desktop) => Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            _ => Value,
        };
        if (string.IsNullOrEmpty(parent) || !Path.IsPathFullyQualified(parent))
        {
            throw new DirectoryNotFoundException("The save folder is unavailable. Choose another folder in Advanced Save.");
        }

        return CreatesClips ? Path.Combine(parent, "Clips") : parent;
    }
}
