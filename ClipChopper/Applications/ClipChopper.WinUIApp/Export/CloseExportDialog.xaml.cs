using System.IO;
using ClipChopper.Editing;
using ClipChopper.WinUIApp.Formatting;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ClipChopper.WinUIApp.Export;

public sealed partial class CloseExportDialog : ContentDialog
{
    private readonly ExportSession _session;

    internal CloseExportDialog(ExportSession session)
    {
        InitializeComponent();
        _session = session;
    }

    internal bool CloseAfterSave { get; private set; }

    internal void ShowProgress(string label, int? percent, string time, bool cancelling, string? saved)
    {
        CloseStatus.Text = percent == null ? label : $"{label}  {percent}%";
        ToolTipService.SetToolTip(CloseStatus, label);
        CloseTime.Text = time;
        CloseProgress.IsIndeterminate = percent == null;
        CloseProgress.Value = percent ?? 0;
        if (cancelling)
        {
            IsSecondaryButtonEnabled = false;
            PrimaryButtonText = "Close when done";
            CloseDetail.Text = "The editor will keep any finished trim.";
        }
        if (saved != null)
        {
            CloseDetail.Text = saved;
            ToolTipService.SetToolTip(CloseDetail, saved);
        }
    }

    internal void ShowResult(ExportResult result)
    {
        Title = result.Cancelled ? "Export cancelled" : "Export complete";
        CloseStatus.Text = result.TargetSize is { ExceedsLimit: true } size
            ? EstimatedSizeLabel.OverLimit(size)
            : result.Cancelled ? "Cleanup complete" : "Saved";
        CloseTime.Text = string.Empty;
        ToolTipService.SetToolTip(CloseStatus, CloseStatus.Text);
        CloseProgress.IsIndeterminate = false;
        CloseProgress.Value = result.Cancelled ? 0 : 100;
        CloseDetail.Text = (result.TrimPath, result.SharePath) switch
        {
            (string trim, string share) => $"{Path.GetFileName(trim)} · {Path.GetFileName(share)}",
            (string trim, _) => Path.GetFileName(trim),
            (_, string share) => Path.GetFileName(share),
            _ => "No new file.",
        };
        ToolTipService.SetToolTip(CloseDetail, CloseDetail.Text);
        IsSecondaryButtonEnabled = false;
        PrimaryButtonText = "Close editor";
    }

    private void FinishClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        CloseAfterSave = true;
    }

    private void CancelClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        if (!IsSecondaryButtonEnabled)
        {
            args.Cancel = true;
            return;
        }
        _session.Cancel();
        CloseAfterSave = true;
    }
}
