using System;

namespace ClipChopper.Compression.TargetSize;

internal sealed class TargetSizeAttempts<TFile> : IDisposable where TFile : class, IEncodedFile
{
    private const int MaxAttempts = 3;
    private readonly long _limitBytes;
    private TargetSizeEncoding<TFile>? _best;

    public TargetSizeAttempts(long limitBytes, int initialKbps)
    {
        _limitBytes = limitBytes;
        Next = new TargetSizePass(1, initialKbps);
    }

    public TargetSizePass? Next { get; private set; }

    public void Record(TFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (ReferenceEquals(file, _best?.File))
        {
            throw new InvalidOperationException("Each pass must return a separate file.");
        }

        try
        {
            var pass = Next ?? throw new InvalidOperationException("The export has no attempts left.");
            var bytes = file.SizeBytes;
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(bytes);
            Next = NextPass(pass, bytes);
            if (_best == null || bytes < _best.Size.ActualBytes)
            {
                var previous = _best;
                _best = new TargetSizeEncoding<TFile>(file, new TargetSizeResult(_limitBytes, bytes, pass.Number));
                previous?.Dispose();
            }
        }
        finally
        {
            if (!ReferenceEquals(file, _best?.File))
            {
                file.Dispose();
            }
        }
    }

    public TargetSizeEncoding<TFile> TakeBest()
    {
        var result = _best ?? throw new InvalidOperationException("No file is available.");
        _best = null;
        return result;
    }

    public void Dispose() => _best?.Dispose();

    private TargetSizePass? NextPass(TargetSizePass pass, long bytes)
    {
        if (bytes <= _limitBytes || pass.Number == MaxAttempts || pass.VideoKbps == 1)
        {
            return null;
        }

        var rate = Math.Max(1, (int)((Int128)pass.VideoKbps * _limitBytes / bytes));
        return new TargetSizePass(pass.Number + 1, rate);
    }
}
