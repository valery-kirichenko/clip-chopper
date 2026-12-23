using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using ClipChopper.Configuration;
using ClipChopper.Domain.Media;
using ClipChopper.Domain.Selection;
using ClipChopper.Editing;
using ClipChopper.WinUIApp.Formatting;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ClipChopper.WinUIApp.AdvancedSave;

public sealed partial class AdvancedSavePreviewPage : Page
{
    private Func<Task<ExportPreview>>? _preview;
    private int _version;

    public AdvancedSavePreviewPage()
    {
        InitializeComponent();
        RefreshPreview.Click += async (_, _) => await RefreshAsync();
        ShowCommands.Expanding += (_, _) => ShowCommands.StartBringIntoView(new BringIntoViewOptions { VerticalAlignmentRatio = 0 });
    }

    internal void SetPreview(Func<Task<ExportPreview>> preview) => _preview = preview;

    internal void Invalidate()
    {
        _version++;
        RefreshPreview.IsEnabled = true;
        Results.Visibility = Visibility.Collapsed;
        PreviewStatus.Visibility = Visibility.Visible;
        PreviewStatus.Text = "Refresh to see the current selection.";
    }

    internal async Task RefreshAsync()
    {
        if (_preview == null)
        {
            return;
        }

        var version = ++_version;
        Results.Visibility = Visibility.Collapsed;
        RefreshPreview.IsEnabled = false;
        PreviewStatus.Visibility = Visibility.Visible;
        PreviewStatus.Text = "Checking the selection…";
        try
        {
            var preview = await _preview();
            if (version == _version)
            {
                Display(preview);
                PreviewStatus.Visibility = Visibility.Collapsed;
                Results.Visibility = Visibility.Visible;
            }
        }
        catch (Exception error)
        {
            if (version == _version)
            {
                PreviewStatus.Text = error.Message;
            }
        }
        finally
        {
            if (version == _version)
            {
                RefreshPreview.IsEnabled = true;
            }
        }
    }

    private void Display(ExportPreview preview)
    {
        var range = preview.Range;
        PreviewFolder.Text = Path.GetDirectoryName(preview.TrimPath ?? preview.SharePath);
        PreviewRange.Text = $"{range.Start:g} – {range.Stop:g}   ·   {(range.Stop - range.Start).TotalSeconds:0.###} s";
        TrimCard.Visibility = preview.TrimPath == null ? Visibility.Collapsed : Visibility.Visible;
        if (preview.TrimPath is { } trim)
        {
            TrimLabel.Text = FileLabel("Trim", trim);
            TrimName.Text = Path.GetFileName(trim);
            TrimSize.Text = EstimatedSizeLabel.Format(preview.TrimBytes);
            var video = preview.Crop is { } crop
                ? $"Crop {crop.Width:0} × {crop.Height:0} · {EditorDefaults.CropEncoder.Name} · {EditorDefaults.CropBitrateKbps} kb/s"
                : "Copy video";
            TrimOptions.Text = $"{video} · {AudioLabel(preview.TrimAudioTracks, null)}";
        }

        ShareCard.Visibility = preview.SharePath == null ? Visibility.Collapsed : Visibility.Visible;
        if (preview.SharePath is { } share)
        {
            var video = preview.Video;
            var audio = AudioLabel(preview.ShareAudioTracks, preview.Audio.Mode == AudioMode.Mix ? preview.MixFormat : null);
            ShareName.Text = Path.GetFileName(share);
            ShareSize.Text = EstimatedSizeLabel.Format(preview.ShareBytes);
            ShareLabel.Text = FileLabel("Main file", share);
            if (video.Reencode)
            {
                var crop = preview.Crop is { } area ? $"Crop {area.Width:0} × {area.Height:0} · " : string.Empty;
                var height = video.Height is int h ? $"{h}p" : "Source height";
                var fps = video.FrameRate is int rate ? $"{rate} fps" : "Source fps";
                var bitrate = video.BitrateKbps is int kbps ? $"{kbps} kb/s" : "Source bitrate";
                ShareOptions.Text = $"{crop}{video.Encoder.Name} · {video.Preset} · {height} · {fps} · {bitrate}\n{audio}";
            }
            else
            {
                ShareOptions.Text = $"Copy video · {audio}";
            }
        }

        var fallback = preview.UsedCreationTime ? "No timestamp in the name. Using the file creation time. " : string.Empty;
        PreviewNote.Text = fallback + preview.Warning;
        PreviewNote.Visibility = string.IsNullOrEmpty(PreviewNote.Text) ? Visibility.Collapsed : Visibility.Visible;
        Commands.Text = preview.Commands;
        ShowCommands.Visibility = string.IsNullOrEmpty(preview.Commands) ? Visibility.Collapsed : Visibility.Visible;
    }

    private static string FileLabel(string title, string path) =>
        VideoExtension.FromSuffix(Path.GetExtension(path)) is { } type ? $"{title} · {type.Label}" : title;

    private static string AudioLabel(IReadOnlyList<int> tracks, string? mixFormat)
    {
        if (tracks.Count == 0)
        {
            return "No audio";
        }

        var source = tracks.Count == 1 ? $"Source audio track {tracks[0]}" : $"Source audio tracks {string.Join(", ", tracks)}";
        return mixFormat == null ? source : $"{source} · Mix to {mixFormat}";
    }
}
