using System;

namespace ClipChopper.Editing;

public readonly record struct ExportStatus(ExportStage Stage, int? Percent, TimeSpan? Remaining, bool IsOverdue, bool IsFinishing);

/// <summary>
/// All times are elapsed since the start of the save.
/// </summary>
public sealed class ExportEstimate(ExportStage stage)
{
    private static readonly TimeSpan EstimateInterval = TimeSpan.FromSeconds(1);
    private ExportStage _stage = stage;
    private double? _percent;
    private double _firstPercent;
    private TimeSpan _firstSample;
    private TimeSpan? _expectedEnd;

    public void Report(ExportProgress progress, TimeSpan elapsed)
    {
        if (progress.Stage != _stage)
        {
            // A late trim notification cannot restart the first stage.
            if (_stage == ExportStage.Encoding)
            {
                return;
            }

            _stage = progress.Stage;
            _percent = null;
            _expectedEnd = null;
        }

        if (progress.Percent is not double percent || !double.IsFinite(percent) || percent < 0 || percent <= _percent)
        {
            return;
        }

        if (_percent == null)
        {
            _firstPercent = percent;
            _firstSample = elapsed;
        }

        _percent = percent;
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
    }

    public ExportStatus Read(TimeSpan elapsed)
    {
        // FFmpeg can report 100 before the file move and history write.
        if (_percent >= 100)
        {
            return new ExportStatus(_stage, null, null, IsOverdue: false, IsFinishing: true);
        }

        var remaining = _expectedEnd - elapsed;
        return new ExportStatus(
            _stage,
            (int?)_percent,
            remaining > TimeSpan.Zero ? remaining : null,
            remaining <= -EstimateInterval,
            IsFinishing: false
        );
    }
}
