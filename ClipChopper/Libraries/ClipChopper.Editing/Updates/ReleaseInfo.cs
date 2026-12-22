using System;
using System.Text.Json.Serialization;
using ClipChopper.Configuration;

namespace ClipChopper.Editing.Updates;

public sealed record ReleaseInfo(string Version, string? ETag)
{
    [JsonIgnore]
    public Uri Page => ProjectLinks.Release($"v{Version}");
}
