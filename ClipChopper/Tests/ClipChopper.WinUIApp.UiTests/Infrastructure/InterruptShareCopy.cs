using ClipChopper.Editing;

namespace ClipChopper.WinUIApp.UiTests.Infrastructure;

internal sealed class InterruptShareCopy(string folder, bool lockCopy) : IProgress<ExportProgress>, IDisposable
{
    private FileStream? _lock;

    public bool Interrupted { get; private set; }

    public void Report(ExportProgress value)
    {
        if (Interrupted || value.Stage != ExportStage.Encoding)
        {
            return;
        }

        var copy = Directory.EnumerateFiles(folder, "*.mp4").Single();
        if (lockCopy)
        {
            _lock = File.OpenRead(copy);
        }
        else
        {
            File.Delete(copy);
        }
        Interrupted = true;
    }

    public void Dispose() => _lock?.Dispose();
}
