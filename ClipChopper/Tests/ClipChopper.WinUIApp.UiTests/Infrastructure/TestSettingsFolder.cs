namespace ClipChopper.WinUIApp.UiTests.Infrastructure;

internal sealed class TestSettingsFolder : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("ClipChopper-Settings-");

    public string Path => _folder.FullName;

    public string FilePath => System.IO.Path.Combine(Path, "settings.json");

    public void Dispose()
    {
        _folder.Delete(recursive: true);
    }
}
