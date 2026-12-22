using ClipChopper.Editing;

namespace ClipChopper.WinUIApp.UiTests.Infrastructure;

internal sealed class ReplacePendingCopy(string folder) : IProgress<ExportProgress>
{
    public string? Replacement { get; private set; }

    public void Report(ExportProgress value)
    {
        if (Replacement != null || value.Stage != ExportStage.Encoding)
        {
            return;
        }

        var path = Directory.EnumerateFiles(folder, "*.mp4").Single();
        File.Delete(path);
        File.WriteAllText(path, CompetingSave.Contents);
        Replacement = path;
    }
}
