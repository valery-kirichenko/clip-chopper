using System;

namespace ClipChopper.Configuration;

public static class ProjectLinks
{
    public static Uri Repository { get; } = new($"https://github.com/{AppConstants.ProjectRepository}");
    public static Uri Issues { get; } = new($"{Repository}/issues");
    public static Uri License { get; } = new($"{Repository}/blob/master/LICENSE");
    public static Uri Licenses { get; } = new($"{Repository}/blob/master/Docs/Clip Chopper - Build and Test.md#licenses");

    public static Uri ReleasesApi { get; } = new($"https://api.github.com/repos/{AppConstants.ProjectRepository}/releases");
    public static Uri LatestReleaseApi { get; } = new($"{ReleasesApi}/latest");

    public static Uri Release(string tag) => new($"{Repository}/releases/tag/{Uri.EscapeDataString(tag)}");
}
