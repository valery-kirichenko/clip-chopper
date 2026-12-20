using System.Globalization;

namespace ClipChopper.WinUIApp.UiTests.Driver;

/// <summary>
/// The marked fragment that the app shows in the ItemStatus of the seek slider.
/// </summary>
public sealed record MarkedRange(int StartMs, int StopMs)
{
    public int this[RangeEdge edge] => edge switch
    {
        RangeEdge.Start => StartMs,
        RangeEdge.Stop => StopMs,
        _ => throw new ArgumentOutOfRangeException(nameof(edge), edge, null),
    };

    /// <summary>
    /// Returns null when the app has not set the status yet.
    /// Throws FormatException when the status is not valid.
    /// </summary>
    public static MarkedRange? Parse(string? status)
    {
        if (string.IsNullOrEmpty(status))
        {
            return null;
        }

        const string startKey = "start=";
        const string stopKey = "stop=";
        if (status.Split(';') is not [var start, var stop] ||
            !start.StartsWith(startKey, StringComparison.Ordinal) || !stop.StartsWith(stopKey, StringComparison.Ordinal) ||
            !int.TryParse(start.AsSpan(startKey.Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out var startMs) ||
            !int.TryParse(stop.AsSpan(stopKey.Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out var stopMs))
        {
            throw new FormatException($"Unexpected ItemStatus of the seek slider: '{status}'.");
        }

        return new MarkedRange(startMs, stopMs);
    }
}
