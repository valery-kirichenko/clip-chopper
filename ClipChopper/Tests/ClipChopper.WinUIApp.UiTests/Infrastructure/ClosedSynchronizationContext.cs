namespace ClipChopper.WinUIApp.UiTests.Infrastructure;

internal sealed class ClosedSynchronizationContext : SynchronizationContext
{
    public int Posts { get; private set; }

    public override void Post(SendOrPostCallback callback, object? state)
    {
        Posts++;
        // Let the task finish so the test can report the late post safely.
        callback(state);
    }
}
