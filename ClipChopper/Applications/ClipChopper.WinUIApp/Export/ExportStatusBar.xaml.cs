using System;
using System.IO;
using ClipChopper.Domain.Selection;
using ClipChopper.Editing;
using ClipChopper.WinUIApp.Formatting;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ClipChopper.WinUIApp.Export;

public sealed partial class ExportStatusBar : UserControl
{
    public ExportStatusBar()
    {
        InitializeComponent();
    }

    internal void ShowSelection(FragmentSelection fragment)
    {
        var start = ClipTime.Format(fragment.Start, fragment.Duration);
        var end = ClipTime.Format(fragment.Stop, fragment.Duration);
        SelectionLabel.Text = $"Selection   {start} – {end}";
    }

    internal void ResetSelection(bool hasVideo)
    {
        ClearNotice();
        SelectionLabel.Text = hasVideo ? string.Empty : "Open a video to start";
    }

    internal void ClearNotice() => ExportNotice.Visibility = Visibility.Collapsed;

    internal void ShowResult(ExportResult result, string? otherSource)
    {
        var trim = Path.GetFileName(result.TrimPath);
        if (result.Cancelled)
        {
            var message = otherSource == null ? "Export cancelled." : $"Export cancelled for {otherSource}.";
            ShowNotice(trim != null ? $"{message} Kept {trim}" : $"{message} No new file.");
        }
        else if (result.TargetSize is { ExceedsLimit: true } size)
        {
            var message = $"{EstimatedSizeLabel.OverLimit(size)} · {Path.GetFileName(result.SharePath)}";
            if (trim != null)
            {
                message += $" · Kept {trim}";
            }
            ShowNotice(otherSource == null ? message : $"{message} · {otherSource}");
        }
        else if (trim != null && (result.Error != null || result.UnavailableEncoder != null))
        {
            ShowNotice($"Kept {trim}");
        }
    }

    private void ShowNotice(string message)
    {
        ExportNotice.Text = message;
        ToolTipService.SetToolTip(ExportNotice, message);
        ExportNotice.Visibility = Visibility.Visible;
    }

    internal void ShowCancel(Button cancel)
    {
        CancelAction.Content = cancel;
        CancelAction.Visibility = Visibility.Visible;
    }

    internal void ShowPendingClose(Button? stay)
    {
        StayAction.Content = stay;
        PendingClose.Visibility = stay == null ? Visibility.Collapsed : Visibility.Visible;
        FitProgress(ActualWidth);
    }

    private void StatusBar_SizeChanged(object sender, SizeChangedEventArgs args)
    {
        ExportNotice.MaxWidth = args.NewSize.Width * 0.65;
        FitProgress(args.NewSize.Width);
    }

    private void FitProgress(double width)
    {
        // Keep both actions reachable before spending space on the estimate and bar.
        CloseNotice.Visibility = width >= 540 ? Visibility.Visible : Visibility.Collapsed;
        var pending = PendingClose.Visibility == Visibility.Visible;
        ExportLabel.Visibility = pending && width < 400 ? Visibility.Collapsed : Visibility.Visible;
        var available = pending ? width - (width >= 540 ? 240 : 112) : width;
        ExportTime.Visibility = available >= 760 ? Visibility.Visible : Visibility.Collapsed;
        ExportBar.Visibility = available >= 560 ? Visibility.Visible : Visibility.Collapsed;
        var fixedWidth = 180.0;
        if (ExportBar.Visibility == Visibility.Visible)
        {
            fixedWidth += ExportBar.Width + ExportPanel.Spacing;
        }
        if (ExportTime.Visibility == Visibility.Visible)
        {
            fixedWidth += ExportTime.MinWidth + ExportPanel.Spacing;
        }
        ExportLabel.MaxWidth = Math.Max(0, available - fixedWidth);
    }

    internal void ShowProgress(string label, int? percent, string time, string? saved)
    {
        if (saved != null && SavedTrim.Text != saved)
        {
            SelectionLabel.Visibility = Visibility.Collapsed;
            SavedTrim.Text = saved;
            ToolTipService.SetToolTip(SavedTrim, saved);
            SavedTrim.Visibility = Visibility.Visible;
        }
        if (ExportLabel.Text != label)
        {
            ExportLabel.Text = label;
            ToolTipService.SetToolTip(ExportLabel, label);
        }
        ExportPercent.Text = percent == null ? string.Empty : $"{percent}%";
        if (ExportTime.Text != time)
        {
            ExportTime.Text = time;
            ToolTipService.SetToolTip(ExportPanel, time.Length == 0 ? null : time);
        }
        ExportBar.IsIndeterminate = percent == null;
        ExportBar.Value = percent ?? 0;
        ExportPanel.Visibility = Visibility.Visible;
    }

    internal void EndProgress()
    {
        SavedTrim.Text = string.Empty;
        SavedTrim.Visibility = Visibility.Collapsed;
        SelectionLabel.Visibility = Visibility.Visible;
        ShowPendingClose(null);
        ExportBar.IsIndeterminate = false;
        ExportPanel.Visibility = Visibility.Collapsed;
        CancelAction.Visibility = Visibility.Collapsed;
        CancelAction.Content = null;
    }
}
