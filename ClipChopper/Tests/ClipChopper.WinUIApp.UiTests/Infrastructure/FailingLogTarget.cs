using NLog;
using NLog.Targets;

namespace ClipChopper.WinUIApp.UiTests.Infrastructure;

internal sealed class FailingLogTarget(bool invalidConfiguration) : FileTarget("fault")
{
    public bool Failed { get; private set; }

    protected override void InitializeTarget()
    {
        if (invalidConfiguration)
        {
            Failed = true;
            throw new NLogConfigurationException("Invalid target.");
        }

        base.InitializeTarget();
    }

    protected override void Write(LogEventInfo logEvent)
    {
        Failed = true;
        throw new IOException("Disk full.", unchecked((int)0x80070070));
    }
}
