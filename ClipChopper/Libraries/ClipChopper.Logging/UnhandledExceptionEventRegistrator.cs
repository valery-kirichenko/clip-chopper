using System;

namespace ClipChopper.Logging;

public static class UnhandledExceptionEventRegistrator
{
    public static void Register(UnhandledExceptionEventHandler eventHandler)
    {
        ArgumentNullException.ThrowIfNull(eventHandler);

        AppDomain.CurrentDomain.UnhandledException += eventHandler;
    }
}
