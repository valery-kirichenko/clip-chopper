using ClipChopper.Editing;

namespace ClipChopper.WinUIApp.UiTests.Infrastructure;

internal sealed class CompetingSave(string path) : IProgress<ExportProgress>
{
    public const string Contents = "Concurrent clip";
    private bool _written;

    public void Report(ExportProgress value)
    {
        if (_written || value.Stage != ExportStage.Trimming)
        {
            return;
        }
        _written = true;
        if (File.Exists(path))
        {
            File.Move(path, path + ".bak");
        }
        File.WriteAllText(path, Contents);
    }
}
