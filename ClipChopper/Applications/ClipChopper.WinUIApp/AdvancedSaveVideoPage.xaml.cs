using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using ClipChopper.Compression;
using ClipChopper.Configuration;
using ClipChopper.Domain;
using ClipChopper.Editing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ClipChopper.WinUIApp;

public sealed partial class AdvancedSaveVideoPage : Page
{
    public AdvancedSaveVideoPage()
    {
        InitializeComponent();
    }

    internal void SetProfile(AdvancedSaveDraft draft)
    {
        var profile = draft.Settings.Video;
        Encode.IsChecked = profile.Reencode;
        CopyVideo.IsChecked = !profile.Reencode;
        foreach (var encoder in VideoSettings.Encoders)
        {
            Encoder.Items.Add(EncoderLabel(encoder));
            if (profile.Encoder == encoder)
            {
                Encoder.SelectedIndex = Encoder.Items.Count - 1;
            }
        }
        SetPresets(profile);
        SetValues(Resolution, ResolutionChoices, VideoSettings.Heights, profile.Height);
        SetValues(FrameRate, FrameRateChoices, VideoSettings.FrameRates, profile.FrameRate);
        SetValues(Bitrate, BitrateChoices, VideoSettings.BitratesKbps, profile.BitrateKbps);

        Encode.Checked += (_, _) => draft.SetVideo(draft.Settings.Video with { Reencode = true });
        CopyVideo.Checked += (_, _) => draft.SetVideo(draft.Settings.Video with { Reencode = false });
        Encoder.SelectionChanged += (_, _) =>
        {
            if (Encoder.SelectedIndex < 0)
            {
                return;
            }

            draft.SetEncoder(VideoSettings.Encoders[Encoder.SelectedIndex]);
            SetPresets(draft.Settings.Video);
        };
        Preset.SelectionChanged += (_, _) =>
        {
            if (Preset.SelectedItem is string preset)
            {
                draft.SetVideo(draft.Settings.Video with { Preset = preset });
            }
        };
        Resolution.TextChanging += (_, _) => UpdateValues();
        FrameRate.TextChanging += (_, _) => UpdateValues();
        Bitrate.TextChanging += (_, _) => UpdateValues();

        void UpdateValues()
        {
            draft.SetVideo(draft.Settings.Video.WithValues(Resolution.Text, FrameRate.Text, Bitrate.Text));
        }
    }

    internal async void ShowEncoders(EncoderCheck encoders)
    {
        RecheckEncoders.Click += async (_, _) =>
        {
            encoders.Refresh();
            await ShowResultsAsync();
        };
        await ShowResultsAsync();

        async Task ShowResultsAsync()
        {
            RecheckEncoders.IsEnabled = false;
            EncoderStatus.Text = "Checking encoders…";
            var available = await encoders.Current;
            if (encoders.Failure is { } failure)
            {
                EncoderStatus.Text = failure;
                return;
            }

            var missing = VideoSettings.Encoders.Except(available).Select(EncoderLabel);
            EncoderStatus.Text = available.Count switch
            {
                0 => "No encoders available",
                var count when count == VideoSettings.Encoders.Count => "All encoders available",
                _ => "Unavailable: " + string.Join(", ", missing),
            };
            RecheckEncoders.IsEnabled = true;
        }
    }

    private static string EncoderLabel(string encoder) => encoder switch
    {
        "libx264" => "H.264 (CPU)",
        "libx265" => "H.265 / HEVC (CPU)",
        "h264_nvenc" => "H.264 (NVIDIA)",
        "hevc_nvenc" => "H.265 / HEVC (NVIDIA)",
        "av1_nvenc" => "AV1 (NVIDIA)",
        _ => encoder,
    };

    private void SetPresets(VideoSettings profile)
    {
        Preset.ItemsSource = VideoSettings.PresetsFor(profile.Encoder);
        Preset.SelectedItem = profile.Preset;
        PresetHint.Text = $"Presets run from {Preset.Items[0]} (fastest) to {Preset.Items[^1]} (slowest).";
    }

    private static void SetValues(TextBox box, Button choices, IReadOnlyList<int> values, int? selected)
    {
        box.Text = selected?.ToString(CultureInfo.InvariantCulture) ?? VideoSettings.Source;
        var menu = new MenuFlyout();
        choices.Flyout = menu;
        AddChoice(VideoSettings.Source);
        foreach (var value in values)
        {
            AddChoice(value.ToString(CultureInfo.InvariantCulture));
        }

        void AddChoice(string text)
        {
            var item = new MenuFlyoutItem { Text = text };
            item.Click += (_, _) => box.Text = text;
            menu.Items.Add(item);
        }
    }

    internal string? ShowProfile(AdvancedSaveDraft draft, long? sourceBitrate, string? sourceError)
    {
        var video = draft.Settings.Video;
        var height = video.HeightError();
        var rate = video.FrameRateError();
        var bitrate = video.BitrateError() ?? sourceError;
        ShowError(ResolutionError, height);
        ShowError(FrameRateError, rate);
        ShowError(BitrateError, bitrate);
        var error = height ?? rate ?? bitrate;
        VideoOptions.Text = error == null
            ? VideoArguments.Build(video, sourceBitrate)
            : video.Reencode ? string.Empty : "Select Re-encode to correct the video settings.";
        return error;

        static void ShowError(TextBlock block, string? message)
        {
            block.Text = message ?? string.Empty;
            block.Visibility = message == null ? Visibility.Collapsed : Visibility.Visible;
        }
    }
}
