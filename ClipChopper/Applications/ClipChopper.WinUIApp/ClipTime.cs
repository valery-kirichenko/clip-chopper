using System;

namespace ClipChopper.WinUIApp;

internal static class ClipTime
{
    public static string Format(long ticks)
    {
        var time = TimeSpan.FromTicks(ticks);
        return FormattableString.Invariant($"{ticks / TimeSpan.TicksPerHour}:{time:mm\\:ss\\.FFFFFFF}").TrimEnd('.');
    }
}
