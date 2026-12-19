using System.IO;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ClipChopper.WinUIApp;

public sealed partial class ExportStatusBar : UserControl
{
    public ExportStatusBar()
    {
        InitializeComponent();
    }

    internal void ShowSelection(long start, long stop) =>
        SelectionLabel.Text = $"Selection   {ClipTime.Format(start)} – {ClipTime.Format(stop)}";

    internal void ResetSelection(bool hasVideo)
    {
        ClearNotice();
        SelectionLabel.Text = hasVideo ? string.Empty : "Open a video to start";
    }

    internal void ClearNotice() => CancelNotice.Visibility = Visibility.Collapsed;

    internal void ShowCancellation(string? otherSource, string? trim)
    {
        var message = otherSource == null ? "Export cancelled." : $"Export cancelled for {otherSource}.";
        CancelNotice.Text = trim != null
            ? $"{message} Kept {Path.GetFileName(trim)}"
            : $"{message} No new file.";
        ToolTipService.SetToolTip(CancelNotice, CancelNotice.Text);
        CancelNotice.Visibility = Visibility.Visible;
    }

    internal void ShowCancel(Button cancel)
    {
        CancelAction.Content = cancel;
        CancelAction.Visibility = Visibility.Visible;
    }

    private void StatusBar_SizeChanged(object sender, SizeChangedEventArgs args)
    {
        CancelNotice.MaxWidth = args.NewSize.Width * 0.65;
        ExportTime.Visibility = args.NewSize.Width >= 760 ? Visibility.Visible : Visibility.Collapsed;
        ExportBar.Visibility = args.NewSize.Width >= 560 ? Visibility.Visible : Visibility.Collapsed;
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
        ExportBar.IsIndeterminate = false;
        ExportPanel.Visibility = Visibility.Collapsed;
        CancelAction.Visibility = Visibility.Collapsed;
        CancelAction.Content = null;
    }
}
