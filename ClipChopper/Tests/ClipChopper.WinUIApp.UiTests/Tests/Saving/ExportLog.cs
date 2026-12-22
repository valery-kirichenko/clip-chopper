using ClipChopper.Editing;

namespace ClipChopper.WinUIApp.UiTests.Tests.Saving;

internal sealed class ExportLog : System.Collections.Concurrent.ConcurrentQueue<ExportProgress>, IProgress<ExportProgress>
{
    public void Report(ExportProgress value) => Enqueue(value);
}
