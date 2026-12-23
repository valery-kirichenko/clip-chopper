using System;

namespace ClipChopper.Editing;

public readonly record struct ExportStatus(
    ExportStage Stage,
    int Attempt,
    string? FileName,
    string? SavedTrim,
    int? Percent,
    TimeSpan? Remaining,
    bool IsOverdue,
    bool IsFinishing
);

/// <summary>
/// All times are elapsed since the start of the save.
/// </summary>
public sealed class ExportEstimate(ExportStage stage)
{
    private static readonly TimeSpan EstimateInterval = TimeSpan.FromSeconds(1);
    private ExportProgress _current = new(stage, null);
    private double _firstPercent;
    private TimeSpan _firstSample;
    private TimeSpan? _expectedEnd;
    private bool _stopped;

    public void Stop()
    {
        _stopped = true;
        _current = _current with { Percent = null };
        _expectedEnd = null;
    }

    public bool Report(ExportProgress progress, TimeSpan elapsed)
    {
        if (_stopped ||
            (progress.Stage == ExportStage.Trimming && _current.Stage == ExportStage.Encoding) ||
            (progress.Stage == _current.Stage && progress.Attempt < _current.Attempt))
        {
            return false;
        }

        var starting = progress.Stage != _current.Stage || progress.Attempt != _current.Attempt || _current.Percent == null;
        if (starting)
        {
            _current = progress with { Percent = null };
            _expectedEnd = null;
        }

        if (progress.Percent is not double percent || !double.IsFinite(percent) || percent < 0 || percent <= _current.Percent)
        {
            return starting;
        }

        if (_current.Percent == null)
        {
            _firstPercent = percent;
            _firstSample = elapsed;
        }

        _current = progress;
        // Do not extrapolate a burst shorter than the countdown resolution.
        var interval = elapsed - _firstSample;
        if (interval >= EstimateInterval && percent < 100)
        {
            // Average from the first measurement to smooth bursts and exclude the probe.
            var seconds = interval.TotalSeconds * (100 - percent) / (percent - _firstPercent);
            if (seconds < (TimeSpan.MaxValue - elapsed).TotalSeconds)
            {
                _expectedEnd = elapsed + TimeSpan.FromSeconds(seconds);
            }
        }
        return true;
    }

    public ExportStatus Read(TimeSpan elapsed)
    {
        // FFmpeg can report 100 before the file move and history write.
        var finishing = _current.Percent >= 100;
        var remaining = finishing ? null : _expectedEnd - elapsed;
        return new ExportStatus(
            _current.Stage,
            _current.Attempt,
            _current.FileName,
            _current.SavedTrim,
            finishing ? null : (int?)_current.Percent,
            remaining > TimeSpan.Zero ? remaining : null,
            remaining <= -EstimateInterval,
            finishing
        );
    }
}
