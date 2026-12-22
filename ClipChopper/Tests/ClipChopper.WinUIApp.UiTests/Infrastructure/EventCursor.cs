using System.Diagnostics.Eventing.Reader;

namespace ClipChopper.WinUIApp.UiTests.Infrastructure;

internal sealed class EventCursor(string log, DateTime start)
{
    private long? _last;

    public void Check(RunGuard guard)
    {
        // A filtered query scans the entire log on every launch. Stop at the previous head instead.
        using var reader = new EventLogReader(new EventLogQuery(log, PathType.LogName) { ReverseDirection = true }) { BatchSize = 1 };
        var previous = _last;
        var first = true;
        while (true)
        {
            using var entry = reader.ReadEvent();
            if (entry == null || entry.RecordId == previous)
            {
                return;
            }
            if (first)
            {
                _last = entry.RecordId;
                first = false;
            }
            if (entry.TimeCreated < start)
            {
                return;
            }

            var image = entry.Id == 1002 ? entry.Properties.FirstOrDefault()?.Value as string : null;
            guard.Observe(entry.ProviderName, entry.Id, entry.Level, image, entry.RecordId);
        }
    }
}
