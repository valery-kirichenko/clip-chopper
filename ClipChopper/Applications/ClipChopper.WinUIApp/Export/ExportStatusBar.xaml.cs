using System.IO;
using ClipChopper.Domain.Selection;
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

    internal void ShowCancellation(string? otherSource, string? trim)
    {
        var message = otherSource == null ? "Export cancelled." : $"Export cancelled for {otherSource}.";
        ShowNotice(trim != null
            ? $"{message} Kept {Path.GetFileName(trim)}"
            : $"{message} No new file.");
    }

    internal void ShowNotice(string message)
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
        var available = pending ? width - 220 : width;
        ExportTime.Visibility = available >= 760 ? Visibility.Visible : Visibility.Collapsed;
        ExportBar.Visibility = available >= 560 ? Visibility.Visible : Visibility.Collapsed;
    }

    internal void ShowProgress(string label, int? percent, string time)
    {
        if (ExportLabel.Text != label)
        {
            ExportLabel.Text = label;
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
        ShowPendingClose(null);
        ExportBar.IsIndeterminate = false;
        ExportPanel.Visibility = Visibility.Collapsed;
        CancelAction.Visibility = Visibility.Collapsed;
        CancelAction.Content = null;
    }
}
