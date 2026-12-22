using System.Collections.Generic;

namespace ClipChopper.Domain.Output;

public sealed class RecentSaveFolders
{
    private readonly List<SaveFolder> _paths = [];

    public IReadOnlyList<SaveFolder> Paths => _paths;

    public SaveFolder Remember(string path)
    {
        var folder = SaveFolder.FromPath(path);
        _paths.Remove(folder);
        _paths.Insert(0, folder);
        return folder;
    }

    public bool Contains(SaveFolder folder) => _paths.Contains(folder);
}
