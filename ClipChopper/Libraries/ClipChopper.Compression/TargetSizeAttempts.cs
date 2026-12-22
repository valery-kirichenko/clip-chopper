using System;

namespace ClipChopper.Compression;

public sealed class TargetSizeAttempts
{
    public const int MaxAttempts = 3;

    private readonly long _limitBytes;

    public TargetSizeAttempts(TargetSizeBudget budget)
    {
        ArgumentNullException.ThrowIfNull(budget);
        if (budget.VideoKbps is not > 0 || budget.LimitBytes <= 0)
        {
            throw new ArgumentException($"Choose a size of at least {budget.MinimumBytes} bytes.", nameof(budget));
        }

        _limitBytes = budget.LimitBytes;
        NextVideoKbps = budget.VideoKbps;
    }

    public int Completed { get; private set; }
    public int? NextVideoKbps { get; private set; }
    public TargetSizeResult? Best { get; private set; }

    /// <summary>
    /// Returns true if the caller should keep this file in place of the previous best.
    /// </summary>
    public bool Record(long actualBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(actualBytes);
        var rate = NextVideoKbps ?? throw new InvalidOperationException("The export has no attempts left.");
        Completed++;
        var keep = Best == null || actualBytes < Best.ActualBytes;
        if (keep)
        {
            Best = new TargetSizeResult(_limitBytes, actualBytes, Completed);
        }

        NextVideoKbps = actualBytes <= _limitBytes || Completed == MaxAttempts || rate == 1
            ? null
            : Math.Max(1, (int)((Int128)rate * _limitBytes / actualBytes));
        return keep;
    }
}
