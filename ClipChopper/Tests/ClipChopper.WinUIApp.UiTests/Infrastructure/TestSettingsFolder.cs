using ClipChopper.Configuration;

namespace ClipChopper.WinUIApp.UiTests.Infrastructure;

internal sealed class TestSettingsFolder : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory(AppConstants.ProductName + "-Settings-");
    private bool _disposed;

    public string Path => _folder.FullName;

    public string FilePath => SettingsFile.GetPath(Path);

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (Directory.Exists(Path))
        {
            _folder.Delete(recursive: true);
        }
    }
}
