using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using ClipChopper.Compression.TargetSize;
using ClipChopper.Domain;
using ClipChopper.Domain.Selection;
using ClipChopper.Editing;
using ClipChopper.Editing.Publication;
using ClipChopper.WinUIApp.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace ClipChopper.WinUIApp.Export;

internal sealed class ExportSession(ExportStatusBar bar, ClipExport export, bool copyVideo) : IProgress<ExportProgress>
{
    private readonly ExportEstimate _estimate = new(export.Mode == SaveMode.ShareOnly ? ExportStage.Encoding : ExportStage.Trimming);
    private readonly Stopwatch _clock = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly Button _cancel = new() { Content = "Cancel" };
    private readonly Button _stay = new() { Content = "Stay open" };
    private CancellationTokenSource? _stop;
    private Task _cancellation = Task.CompletedTask;
    private CloseExportDialog? _dialog;
    private Task _decision = Task.CompletedTask;
    private bool _detached;

    public bool CloseAfterSave { get; private set; }
    public bool IsChoosing => _dialog is { CloseAfterSave: false };
    public string? CancellationError { get; private set; }

    public async Task<ExportResult> RunAsync(EncodingRange range, ClipStreams streams, CropRegion? crop, PickedFile? selection)
    {
        using var stop = new CancellationTokenSource();
        _stop = stop;
        AutomationProperties.SetAutomationId(_cancel, "CancelExport");
        AutomationProperties.SetName(_cancel, "Cancel export");
        _cancel.Click += CancelClick;
        AutomationProperties.SetAutomationId(_stay, "StayOpen");
        AutomationProperties.SetName(_stay, "Stay open after export");
        _stay.Click += StayClick;
        bar.ShowCancel(_cancel);
        _clock.Start();
        _timer.Tick += Tick;
        _timer.Start();
        Refresh();

        ExportResult? result = null;
        try
        {
            result = await export.SaveAsync(range, streams, crop, selection, this, stop.Token);
            return result;
        }
        finally
        {
            try
            {
                await _cancellation;
            }
            catch (Exception exception)
            {
                // A callback failure must not replace the export result.
                CancellationError = exception.Message;
            }

            _stop = null;
            Detach();
            if (bar.XamlRoot != null)
            {
                bar.EndProgress();
            }
            var success = result is { Error: null, UnavailableEncoder: null, HistoryWarning: null } && CancellationError == null;
            if (_dialog != null)
            {
                if (success && result != null)
                {
                    _dialog.ShowResult(result);
                }
                else
                {
                    _dialog.Hide();
                }
            }
            await _decision;
            CloseAfterSave &= success;
        }
    }

    public void Detach()
    {
        if (_detached)
        {
            return;
        }

        _detached = true;
        _estimate.Stop();
        _timer.Stop();
        _timer.Tick -= Tick;
        _cancel.Click -= CancelClick;
        _stay.Click -= StayClick;
    }

    public Task AskBeforeClosingAsync()
    {
        if (_stop == null || _dialog != null || _detached)
        {
            return _decision;
        }

        StayOpen();
        _dialog = new CloseExportDialog(this);
        Refresh();
        _decision = ReadDecisionAsync(_dialog);
        return _decision;
    }

    private async Task ReadDecisionAsync(CloseExportDialog dialog)
    {
        try
        {
            await WindowAppearance.ShowDialogAsync(dialog, bar);
            CloseAfterSave = dialog.CloseAfterSave;
            if (CloseAfterSave && _stop is { IsCancellationRequested: false } && !_detached)
            {
                bar.ShowPendingClose(_stay);
            }
        }
        finally
        {
            _dialog = null;
        }
    }

    private void StayClick(object sender, RoutedEventArgs args) => StayOpen();

    private void StayOpen()
    {
        CloseAfterSave = false;
        bar.ShowPendingClose(null);
    }

    private void CancelClick(object sender, RoutedEventArgs args)
    {
        StayOpen();
        Cancel();
    }

    internal void Cancel()
    {
        if (_detached || _stop == null || _stop.IsCancellationRequested)
        {
            return;
        }

        _cancel.IsEnabled = false;
        _estimate.Stop();
        _cancellation = _stop.CancelAsync();
        Refresh();
    }

    public void Report(ExportProgress progress)
    {
        var elapsed = _clock.Elapsed;
        bar.DispatcherQueue.TryEnqueue(() =>
        {
            if (_estimate.Report(progress, elapsed))
            {
                Refresh();
            }
        });
    }

    private void Tick(object? sender, object? args) => Refresh();

    private void Refresh()
    {
        if (_detached || _stop == null)
        {
            return;
        }

        var status = _estimate.Read(_clock.Elapsed);
        var cancelling = _stop.IsCancellationRequested;
        var label = DescribeStage(status, cancelling);
        var saved = status.SavedTrim == null ? null : $"Saved {status.SavedTrim}";
        var percent = cancelling ? null : status.Percent;
        var time = cancelling ? string.Empty : DescribeTime(status);
        bar.ShowProgress(label, percent, time, saved);
        _dialog?.ShowProgress(label, percent, time, cancelling, saved);
    }

    private string DescribeStage(ExportStatus status, bool cancelling)
    {
        if (status.FileName is not { } file)
        {
            return cancelling ? "Cancelling…" : "Preparing export…";
        }
        var action = status.Stage switch
        {
            _ when cancelling => "Cancelling",
            _ when status.IsFinishing => "Finishing",
            ExportStage.Trimming => "Trimming",
            _ when copyVideo => "Copying",
            _ => "Encoding",
        };
        var label = $"{action} {file}";
        return status.Attempt == 1
            ? label
            : $"Retry {status.Attempt - 1} of {TargetSizePass.MaxRetries} · {label}";
    }

    private static string DescribeTime(ExportStatus status)
    {
        if (status.IsOverdue)
        {
            return "Taking longer than expected";
        }
        if (status.Remaining is not TimeSpan left)
        {
            return string.Empty;
        }

        var time = left.TotalMinutes >= 1 ? $"{Math.Round(left.TotalMinutes, MidpointRounding.AwayFromZero)} min" : $"{Math.Ceiling(left.TotalSeconds)} s";
        return $"About {time} left";
    }
}
