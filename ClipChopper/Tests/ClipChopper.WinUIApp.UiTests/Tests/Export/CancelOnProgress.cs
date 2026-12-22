using ClipChopper.Editing;

namespace ClipChopper.WinUIApp.UiTests.Tests.Export;

internal sealed class CancelOnProgress(ExportStage stage, CancellationTokenSource stop) : IProgress<ExportProgress>
{
    public bool ReachedEnd { get; private set; }

    public void Report(ExportProgress value)
    {
        if (value.Stage != stage || value.Percent is not double percent)
        {
            return;
        }

        ReachedEnd |= percent >= 100;
        // A short stream copy can finish before the first progress update.
        if (stage == ExportStage.Encoding || ReachedEnd)
        {
            stop.Cancel();
        }
    }
}
