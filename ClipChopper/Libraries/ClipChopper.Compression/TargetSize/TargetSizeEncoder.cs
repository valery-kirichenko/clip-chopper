using System;
using System.Threading;
using System.Threading.Tasks;

namespace ClipChopper.Compression.TargetSize;

public sealed class TargetSizeEncoder<TFile> where TFile : class, IEncodedFile
{
    private readonly ITargetSizePassEncoder<TFile> _encoder;
    private readonly long _limitBytes;
    private readonly int _initialKbps;

    public TargetSizeEncoder(TargetSizeBudget budget, ITargetSizePassEncoder<TFile> encoder)
    {
        ArgumentNullException.ThrowIfNull(budget);
        ArgumentNullException.ThrowIfNull(encoder);
        if (budget.VideoKbps is not > 0 || budget.LimitBytes <= 0)
        {
            throw new ArgumentException($"Choose a size of at least {budget.MinimumBytes} bytes.", nameof(budget));
        }

        _encoder = encoder;
        _limitBytes = budget.LimitBytes;
        _initialKbps = budget.VideoKbps.Value;
    }

    /// <summary>
    /// Return the first file that fits or the smallest file if all exceed the limit.
    /// The caller owns the result and must dispose it after use.
    /// </summary>
    public async Task<TargetSizeEncoding<TFile>> EncodeAsync(CancellationToken cancellationToken = default)
    {
        using var attempts = new TargetSizeAttempts<TFile>(_limitBytes, _initialKbps);
        while (attempts.Next is { } pass)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var file = await _encoder.EncodeAsync(pass, cancellationToken);
            attempts.Record(file);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return attempts.TakeBest();
    }
}
