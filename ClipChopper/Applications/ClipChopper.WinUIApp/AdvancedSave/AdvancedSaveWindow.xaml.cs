using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using ClipChopper.Configuration;
using ClipChopper.Editing;
using ClipChopper.Editing.Encoding;
using ClipChopper.Editing.Playback;
using ClipChopper.WinUIApp.Windowing;
using Microsoft.UI.Xaml;

namespace ClipChopper.WinUIApp.AdvancedSave;

public sealed partial class AdvancedSaveWindow : Window
{
    private VideoFile? _source;
    private Task<long?>? _bitrate;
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
            _bitrate = null;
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

    internal string? CheckVideo()
    {
        if (_videoError != null)
        {
            Pages.SelectedItem = VideoTab;
        }
        return _videoError;
    }

    internal void SetSource(VideoFile? source)
    {
        _source = source;
        _bitrate = null;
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

    private void UpdateVideo()
    {
        if (!Draft.Settings.Video.NeedsSourceBitrate())
        {
            _bitrate = null;
            ShowVideo(null, null);
            return;
        }

        if (_source == null)
        {
            ShowVideo(null, "Open a recording or enter a bitrate.");
            return;
        }

        if (_bitrate == null)
        {
            _bitrate = _source.ReadVideoBitrateAsync();
            var queue = DispatcherQueue;
            _ = _bitrate.ContinueWith(completed =>
            {
                _ = completed.Exception;
                queue.TryEnqueue(() =>
                {
                    if (completed == _bitrate)
                    {
                        SaveStatus.Visibility = Visibility.Collapsed;
                        ShowBitrate(completed);
                    }
                });
            }, TaskScheduler.Default);
        }
        ShowBitrate(_bitrate);
    }

    private void ShowBitrate(Task<long?> check)
    {
        if (!check.IsCompleted)
        {
            ShowVideo(null, "Checking the source video bitrate…");
            return;
        }

        var bitrate = check.IsCompletedSuccessfully ? check.Result : null;
        ShowVideo(bitrate, bitrate is > 0 ? null : "The source video bitrate is unknown. Enter a bitrate.");
    }

    private void ShowVideo(long? bitrate, string? error)
    {
        _videoError = VideoPage.ShowProfile(Draft, bitrate, error);
        UpdateActions();
    }

    private void UpdateActions()
    {
        PreviewTab.IsEnabled = _videoError == null && !OutputPage.HasNameError;
        SaveDefault.IsEnabled = _videoError == null && Draft.Settings.OutputFolder != null;
        SaveOnce.IsEnabled = SaveDefault.IsEnabled && !OutputPage.HasNameError;
    }

    internal void InvalidatePreview()
    {
        if (PreviewTab.IsSelected)
        {
            PreviewPage.Invalidate();
        }
    }

    internal void ShowCrop(bool enabled)
    {
        InvalidatePreview();
        OutputPage.IsCropping = enabled;
        OutputPage.ShowShareMode(Draft.Settings);
    }
}
