using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ClipChopper.Domain;

public readonly record struct SaveFolder(string? Value)
{
    public static SaveFolder Source => default;
    public static SaveFolder SourceClips { get; } = new(nameof(SourceClips));
    public static SaveFolder Videos { get; } = new(nameof(Videos));
    public static SaveFolder VideosClips { get; } = new(nameof(VideosClips));
    public static SaveFolder Desktop { get; } = new(nameof(Desktop));

    public static IReadOnlyList<SaveFolder> Common { get; } = [Source, SourceClips, Videos, VideosClips, Desktop];

    public bool IsCommon => Common.Contains(this);
    public bool IsValid => IsCommon || (Value != null && Path.IsPathFullyQualified(Value) && Value.IndexOfAny(Path.GetInvalidPathChars()) < 0);

    public string Label => Value switch
    {
        null => "Source folder",
        nameof(SourceClips) => "Source folder / Clips",
        nameof(VideosClips) => "Videos / Clips",
        _ => Value,
    };

    public bool CreatesClips => this == SourceClips || this == VideosClips;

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
