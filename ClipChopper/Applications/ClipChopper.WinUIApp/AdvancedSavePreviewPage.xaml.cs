using System;
using System.IO;
using System.Threading.Tasks;
using ClipChopper.Configuration;
using ClipChopper.Domain;
using ClipChopper.Editing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ClipChopper.WinUIApp
{
    public sealed partial class AdvancedSavePreviewPage : Page
    {
        private Func<Task<ExportPreview>>? _preview;
        private int _version;

        public AdvancedSavePreviewPage()
        {
            InitializeComponent();
            RefreshPreview.Click += async (_, _) => await RefreshAsync();
            ShowCommands.Click += (_, _) =>
            {
                CommandPanel.Visibility = ShowCommands.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
                if (CommandPanel.Visibility == Visibility.Visible)
                {
                    CommandPanel.StartBringIntoView();
                }
            };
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
            PreviewRange.Text = $"{range.Start:g} – {range.Stop:g}   ·   {(range.Stop - range.Start).TotalSeconds:0.###} s";
            TrimCard.Visibility = preview.TrimPath == null ? Visibility.Collapsed : Visibility.Visible;
            if (preview.TrimPath is { } trim)
            {
                TrimLabel.Text = preview.Crop == null ? "Trim" : "Cropped video";
                TrimName.Text = Path.GetFileName(trim);
                TrimSize.Text = SizeLabel(preview.TrimBytes);
                TrimOptions.Text = preview.Crop is { } crop
                    ? $"{crop.Width:0} × {crop.Height:0} · {EditorDefaults.CropEncoder} · {EditorDefaults.CropBitrateKbps} kb/s"
                    : "Copy video and audio without re-encoding";
            }

            ShareCard.Visibility = preview.SharePath == null ? Visibility.Collapsed : Visibility.Visible;
            if (preview.SharePath is { } share)
            {
                var video = preview.Video;
                var source = preview.Mode == SaveMode.ShareFromTrim ? "Finished trim" : "Original marks";
                var height = video.Height is int h ? $"{h}p" : "Source height";
                var fps = video.FrameRate is int rate ? $"{rate} fps" : "Source fps";
                var bitrate = video.BitrateKbps is int kbps ? $"{kbps} kb/s" : "Source bitrate";
                var audio = preview.Audio.Mode switch
                {
                    AudioMode.Mix => "Mix to AAC",
                    AudioMode.Copy => "Copy all audio",
                    _ => preview.Audio.StreamIndices.Count == 0 ? "No audio" : $"Selected audio tracks: {preview.Audio.StreamIndices.Count}",
                };
                ShareName.Text = Path.GetFileName(share);
                ShareSize.Text = SizeLabel(preview.ShareBytes);
                ShareOptions.Text = $"{video.Encoder} · {video.Preset} · {height} · {fps} · {bitrate}\n{source} · {audio}";
            }

            var fallback = preview.UsedCreationTime ? "No timestamp in the name. Using the file creation time. " : "";
            PreviewNote.Text = fallback + preview.Warning;
            PreviewNote.Visibility = string.IsNullOrEmpty(PreviewNote.Text) ? Visibility.Collapsed : Visibility.Visible;
            Commands.Text = preview.Commands;
            ShowCommands.Visibility = string.IsNullOrEmpty(preview.Commands) ? Visibility.Collapsed : Visibility.Visible;
            CommandPanel.Visibility = ShowCommands.IsChecked == true && preview.Commands.Length > 0
                ? Visibility.Visible : Visibility.Collapsed;
        }

        private static string SizeLabel(long? bytes) => bytes switch
        {
            null => "Size unknown",
            < 1_000_000 => $"≈ {bytes / 1000.0:0.#} kB",
            _ => $"≈ {bytes / 1_000_000.0:0.#} MB",
        };
    }
}
