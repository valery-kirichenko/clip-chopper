using ClipChopper.Editing;

namespace ClipChopper.WinUIApp.UiTests.Tests.Export;

internal sealed class CancelOnProgress(ExportStage stage, bool atEnd, CancellationTokenSource stop) : IProgress<ExportProgress>
{
    public bool ReachedEnd { get; private set; }

    public void Report(ExportProgress value)
    {
        if (value.Stage != stage || value.Percent is not double percent)
        {
            return;
        }

        ReachedEnd |= percent >= 100;
        if (!atEnd || ReachedEnd)
        {
            stop.Cancel();
        }
    }
}
