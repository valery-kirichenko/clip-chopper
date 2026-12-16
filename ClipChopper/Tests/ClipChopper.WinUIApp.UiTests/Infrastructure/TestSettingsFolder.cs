using ClipChopper.Configuration;

namespace ClipChopper.WinUIApp.UiTests.Infrastructure;

internal sealed class TestSettingsFolder : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory(AppConstants.ProductName + "-Settings-");

    public string Path => _folder.FullName;

    public string FilePath => SettingsFile.GetPath(Path);

    public void Dispose()
    {
        _folder.Delete(recursive: true);
    }
}
