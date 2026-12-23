using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Threading.Tasks;
using ClipChopper.Configuration;
using ClipChopper.Domain;
using ClipChopper.Domain.Media;
using ClipChopper.Domain.Selection;
using ClipChopper.Editing;
using ClipChopper.Editing.Encoding;
using ClipChopper.Editing.Planning;
using ClipChopper.Editing.Playback;
using ClipChopper.WinUIApp.Windowing;
using Microsoft.UI.Xaml;

namespace ClipChopper.WinUIApp.AdvancedSave;

public sealed partial class AdvancedSaveWindow : Window
{
    private VideoFile? _source;
    private Task<RecordingOutputs>? _outputs;
    private ClipStreams? _streams;
    private EncodingRange? _range;
    private string? _videoError;

    internal AdvancedSaveDraft Draft { get; }
    internal event Action<AdvancedSaveWindow>? SaveRequested;

    internal AdvancedSaveWindow(
        AdvancedSavePreferences preferences,
        ObservableCollection<AudioTrack> audioTracks,
        EncoderCheck encoders,
        Func<Task<ExportPreview>> preview
    )
    {
        Draft = preferences.CreateDraft();
        InitializeComponent();
        WindowTitleBar.Title = Title;
        WindowAppearance.MatchCaptionButtons(this, WindowTitleBar);
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(WindowTitleBar);
        AudioPage.SetTracks(Draft, audioTracks);
        VideoPage.SetProfile(Draft);
        VideoPage.ShowEncoders(encoders);
        OutputPage.SetOutput(Draft, AppWindow.Id, preferences.RecentFolders, audioTracks);
        PreviewPage.SetPreview(preview);
        Pages.SelectionChanged += async (_, _) =>
        {
            SaveStatus.Visibility = Visibility.Collapsed;
            PageScroll.ChangeView(null, 0, null, true);
            OutputPage.ShowShareMode(Draft.Settings);
            if (PreviewTab.IsSelected)
            {
                await PreviewPage.RefreshAsync();
            }
            else
            {
                PreviewPage.Invalidate();
            }
        };
        Draft.Changed += DraftChanged;
        Closed += (_, _) =>
        {
            Draft.Changed -= DraftChanged;
            _source = null;
            _outputs = null;
            _streams = null;
        };
        SaveDefault.Click += (_, _) =>
        {
            if (Draft.Settings.EncoderError is { } error)
            {
                ShowStatus(error);
                return;
            }

            var message = preferences.TrySaveAsDefault(Draft)
                ? "Quick Save defaults saved."
                : $"Could not update {SettingsFile.FileName}. Quick Save still uses the previous settings.";
            ShowStatus(message);
        };
        SaveOnce.Click += (_, _) => SaveRequested?.Invoke(this);
        Cancel.Click += (_, _) => Close();
        OutputPage.NameValidityChanged += (_, _) => UpdateActions();
        preferences.SavingChanged += SavingChanged;
        Closed += (_, _) =>
        {
            preferences.SavingChanged -= SavingChanged;
            PreviewPage.Invalidate();
        };
    }

    internal void ShowStatus(string message)
    {
        SaveStatus.Text = message;
        SaveStatus.Visibility = Visibility.Visible;
    }

    internal async Task<bool> CheckOutputsAsync(string? pickedPath)
    {
        if (_outputs is { IsFaulted: true } or { IsCanceled: true })
        {
            _outputs = null;
            UpdateVideo();
        }
        if (_outputs is not { } probe)
        {
            return false;
        }
        RecordingOutputs outputs;
        try
        {
            outputs = await probe;
        }
        catch (Exception) when (probe != _outputs)
        {
            return false;
        }
        if (probe != _outputs || _streams == null)
        {
            return false;
        }
        if (pickedPath == null && OutputPage.HasNameError)
        {
            Pages.SelectedItem = OutputTab;
            return false;
        }

        var settings = Draft.Settings;
        if (pickedPath != null)
        {
            if (VideoExtension.FromSuffix(Path.GetExtension(pickedPath)) is not { } picked)
            {
                ShowStatus("Choose a supported video file type.");
                return false;
            }
            settings = settings.Mode == SaveMode.ShareOnly
                ? settings with { ShareExtension = picked }
                : settings with { OutputExtension = picked };
            if (settings.Mode == SaveMode.ShareOnly && settings.TargetMegabytes != null &&
                PreviewTarget(settings).Error is { } error)
            {
                ShowStatus($"{picked.Label}: {error}");
                return false;
            }
        }

        var summary = outputs.Describe(settings, _streams, OutputPage.Crop != null);
        if (summary.FormatError is { } reason)
        {
            ShowStatus(reason);
            return false;
        }

        // A different trim format in Save as can bring the second file back.
        if (summary.FileCount != 2 || !OutputPage.HasInvalidMainName)
        {
            return true;
        }
        Pages.SelectedItem = OutputTab;
        ShowStatus(OutputPage.HasNameError
            ? "Correct the main file name before saving to this format."
            : "Change the trim format here to edit the main file name.");
        return false;
    }

    internal string? CheckVideo(bool saveAs)
    {
        // For a single main file, Save as can replace the incompatible draft container.
        if (saveAs && Draft.Settings is { Mode: SaveMode.ShareOnly, TargetMegabytes: > 0 } &&
            OutputPage.Crop is not { HasPixels: false })
        {
            return null;
        }
        if (_videoError != null)
        {
            Pages.SelectedItem = VideoTab;
        }
        return _videoError;
    }

    internal void SetSource(VideoFile? source)
    {
        _source = source;
        OutputPage.Crop = null;
        _outputs = null;
        _streams = null;
        _range = null;
        OutputPage.SetSource(Draft, source?.File);
        InvalidatePreview();
        UpdateVideo();
    }

    private void SavingChanged()
    {
        OutputPage.RefreshNames(Draft.Settings);
        InvalidatePreview();
    }

    private void DraftChanged(object? sender, EventArgs args)
    {
        SaveStatus.Visibility = Visibility.Collapsed;
        InvalidatePreview();
        UpdateVideo();
    }

    internal void SetStreams(ClipStreams streams, EncodingRange range)
    {
        _streams = streams;
        _range = range;
        UpdateVideo();
    }

    internal void SetRange(EncodingRange range)
    {
        _range = range;
        InvalidatePreview();
        UpdateVideo();
    }

    private void UpdateVideo()
    {
        if (_source != null && _outputs == null)
        {
            _outputs = _source.ReadOutputsAsync();
            var queue = DispatcherQueue;
            _ = _outputs.ContinueWith(completed =>
            {
                _ = completed.Exception;
                queue.TryEnqueue(() =>
                {
                    if (completed == _outputs)
                    {
                        UpdateVideo();
                    }
                });
            }, TaskScheduler.Default);
        }

        var settings = Draft.Settings;
        if (settings.TargetMegabytes != null)
        {
            var target = PreviewTarget(settings);
            var video = settings.VideoForExport() with { BitrateKbps = target.VideoKbps };
            _videoError = VideoPage.ShowProfile(video, settings.ShareExtension, OutputPage.Crop, null, target.Error);
            VideoPage.ShowEstimate(_videoError == null ? target.Estimate : null);
            UpdateActions();
        }
        else if (!settings.Video.NeedsSourceBitrate())
        {
            ShowVideo(null, null);
        }
        else if (_outputs == null)
        {
            ShowVideo(null, "Open a recording or enter a bitrate.");
        }
        else if (!_outputs.IsCompleted)
        {
            ShowVideo(null, "Checking the source video bitrate…");
        }
        else
        {
            var bitrate = _outputs.IsCompletedSuccessfully ? _outputs.Result.VideoBitrate : null;
            ShowVideo(bitrate, bitrate is > 0 ? null : "The source video bitrate is unknown. Enter a bitrate.");
        }
    }

    private TargetSizePreview PreviewTarget(AdvancedSaveSettings settings) =>
        _outputs is { IsCompletedSuccessfully: true } && _range is { } range
            ? _outputs.Result.PreviewTargetSize(settings, range)
            : new(null, null, _outputs is { IsCompleted: false } ? "Checking the recording…" : "Open a recording first.");

    private void ShowVideo(long? bitrate, string? error)
    {
        var settings = Draft.Settings;
        var container = settings.Mode == SaveMode.Trim
            ? settings.OutputExtension ?? _source?.Extension
            : settings.ShareExtension;
        _videoError = VideoPage.ShowProfile(settings.Video, container, OutputPage.Crop, bitrate, error);
        var estimate = _videoError == null && _outputs is { IsCompletedSuccessfully: true } && _range is { } range
            ? _outputs.Result.EstimateMainFile(settings, range)
            : null;
        VideoPage.ShowEstimate(estimate);
        UpdateActions();
    }

    private OutputSummary? DescribeOutputs(AdvancedSaveSettings settings) =>
        _outputs is { IsCompletedSuccessfully: true } && _streams != null
            ? _outputs.Result.Describe(settings, _streams, OutputPage.Crop != null)
            : null;

    private void UpdateActions()
    {
        var summary = DescribeOutputs(Draft.Settings);
        OutputPage.ShowSummary(summary);
        SaveOnce.Content = summary switch
        {
            { Duplicate: true } => "Save trim",
            { FileCount: 2 } => "Save 2 files",
            _ => "Save",
        };
        PreviewTab.IsEnabled = _videoError == null && !OutputPage.HasNameError;
        var canSave = _videoError == null && Draft.Settings.OutputFolder != null;
        SaveDefault.IsEnabled = canSave && Draft.Settings.TargetMegabytes == null;
        SaveOnce.IsEnabled = canSave && !OutputPage.HasNameError;
    }

    internal void InvalidatePreview()
    {
        if (PreviewTab.IsSelected)
        {
            PreviewPage.Invalidate();
        }
    }

    internal void ShowCrop(CropRegion? crop)
    {
        if (OutputPage.Crop == crop)
        {
            return;
        }
        SaveStatus.Visibility = Visibility.Collapsed;
        InvalidatePreview();
        OutputPage.Crop = crop;
        OutputPage.ShowShareMode(Draft.Settings);
        UpdateVideo();
    }
}
