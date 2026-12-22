using ClipChopper.Editing;

namespace ClipChopper.WinUIApp.UiTests.Tests.Export;

internal sealed class RemoveTestSourceOnEncode(string path) : IProgress<ExportProgress>
{
    public void Report(ExportProgress progress)
    {
        if (progress.Stage == ExportStage.Encoding)
        {
            File.Delete(path);
        }
    }
}
