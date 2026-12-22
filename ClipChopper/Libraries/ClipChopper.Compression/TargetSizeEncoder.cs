using System;
using System.Threading;
using System.Threading.Tasks;

namespace ClipChopper.Compression;

public sealed class TargetSizeEncoder
{
    private const int MaxAttempts = 3;
    private readonly long _limitBytes;
    private readonly int _initialKbps;

    public TargetSizeEncoder(TargetSizeBudget budget)
    {
        ArgumentNullException.ThrowIfNull(budget);
        if (budget.VideoKbps is not > 0 || budget.LimitBytes <= 0)
        {
            throw new ArgumentException($"Choose a size of at least {budget.MinimumBytes} bytes.", nameof(budget));
        }

        _limitBytes = budget.LimitBytes;
        _initialKbps = budget.VideoKbps.Value;
    }

    /// <summary>
    /// Each pass transfers a fresh validated output and its byte count to the encoder.
    /// A pass that fails before returning must clean up its own partial output.
    /// The encoder disposes all completed outputs except the winner, which belongs to the caller.
    /// </summary>
    public async Task<(T Output, TargetSizeResult Size)> EncodeAsync<T>(
        Func<TargetSizePass, CancellationToken, Task<(T Output, long Bytes)>> encodeOnce,
        CancellationToken cancellationToken = default
    ) where T : class, IDisposable
    {
        ArgumentNullException.ThrowIfNull(encodeOnce);
        var rate = _initialKbps;
        (T Output, TargetSizeResult Size)? best = null;
        try
        {
            for (var number = 1; ; number++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var (output, bytes) = await encodeOnce(new TargetSizePass(number, rate), cancellationToken);
                ArgumentNullException.ThrowIfNull(output);
                if (ReferenceEquals(output, best?.Output))
                {
                    throw new InvalidOperationException("Each pass must return a separate output.");
                }
                if (bytes <= 0)
                {
                    output.Dispose();
                    throw new ArgumentOutOfRangeException(nameof(bytes));
                }

                if (best == null || bytes < best.Value.Size.ActualBytes)
                {
                    var previous = best;
                    best = (output, new TargetSizeResult(_limitBytes, bytes, number));
                    previous?.Output.Dispose();
                }
                else
                {
                    output.Dispose();
                }

                cancellationToken.ThrowIfCancellationRequested();
                if (bytes <= _limitBytes || number == MaxAttempts || rate == 1)
                {
                    return best.Value;
                }
                rate = Math.Max(1, (int)((Int128)rate * _limitBytes / bytes));
            }
        }
        catch
        {
            best?.Output.Dispose();
            throw;
        }
    }
}
