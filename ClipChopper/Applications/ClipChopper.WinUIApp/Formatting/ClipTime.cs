using System;

namespace ClipChopper.WinUIApp.Formatting;

internal static class ClipTime
{
    public static string Format(long ticks, long duration)
    {
        var time = TimeSpan.FromTicks(ticks);
        var clock = duration >= TimeSpan.TicksPerHour
            ? FormattableString.Invariant($"{ticks / TimeSpan.TicksPerHour}:{time:mm\\:ss\\.FFFFFFF}")
            : FormattableString.Invariant($"{time:m\\:ss\\.FFFFFFF}");
        return clock.TrimEnd('.');
    }
}
