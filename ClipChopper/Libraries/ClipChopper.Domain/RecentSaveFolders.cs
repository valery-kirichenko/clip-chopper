using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ClipChopper.Domain;

public sealed class RecentSaveFolders
{
    private readonly List<string> _paths = [];

    public IReadOnlyList<string> Paths => _paths;

    public SaveFolder Remember(string path)
    {
        var folder = Path.TrimEndingDirectorySeparator(path);
        _paths.RemoveAll(item => string.Equals(item, folder, StringComparison.OrdinalIgnoreCase));
        _paths.Insert(0, folder);
        return new SaveFolder(folder);
    }

    public bool Contains(SaveFolder folder)
    {
        return _paths.Contains(folder.Value, StringComparer.OrdinalIgnoreCase);
    }
}
