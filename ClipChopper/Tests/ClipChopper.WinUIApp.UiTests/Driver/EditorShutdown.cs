namespace ClipChopper.WinUIApp.UiTests.Driver;

internal static class EditorShutdown
{
    public static void Close(Action? requestClose, Func<TimeSpan, bool> waitForExit, Action terminateJob)
    {
        requestClose?.Invoke();
        if (waitForExit(UiTiming.Timeout))
        {
            return;
        }

        terminateJob();
        throw new TimeoutException(waitForExit(UiTiming.Timeout)
            ? "The editor or a child process needed a forced stop."
            : "The editor job is still active after a forced stop.");
    }
}
