using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using ClipChopper.Compression.Arguments;
using ClipChopper.Configuration;
using ClipChopper.Domain;
using ClipChopper.Domain.Media;
using ClipChopper.Domain.Selection;
using ClipChopper.Editing.Encoding;
using ClipChopper.Editing.Planning;
using ClipChopper.WinUIApp.Formatting;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ClipChopper.WinUIApp.AdvancedSave;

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
        foreach (var encoder in VideoEncoder.All)
        {
            Encoder.Items.Add(encoder.DisplayName);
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

            draft.SetEncoder(VideoEncoder.All[Encoder.SelectedIndex]);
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
        RateMode.SelectionChanged += (_, _) =>
        {
            var target = RateMode.SelectedIndex == 1;
            TargetFields.Visibility = target ? Visibility.Visible : Visibility.Collapsed;
            HeightField.Visibility = FrameRateField.Visibility = BitrateField.Visibility =
                target ? Visibility.Collapsed : Visibility.Visible;
            draft.SetTargetSize(target ? TargetMegabytes.Text : null);
        };
        TargetMegabytes.TextChanging += (_, _) =>
        {
            if (RateMode.SelectedIndex == 1)
            {
                draft.SetTargetSize(TargetMegabytes.Text);
            }
        };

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

            var missing = VideoEncoder.All.Where(encoder => !available.Contains(encoder.Name)).Select(encoder => encoder.DisplayName);
            EncoderStatus.Text = available.Count switch
            {
                0 => "No encoders available",
                var count when count == VideoEncoder.All.Count => "All encoders available",
                _ => "Unavailable: " + string.Join(", ", missing),
            };
            RecheckEncoders.IsEnabled = true;
        }
    }

    private void SetPresets(VideoSettings profile)
    {
        Preset.ItemsSource = profile.Encoder.Presets;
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

    internal void ShowEstimate(FileSizeEstimate? estimate)
    {
        var size = EstimatedSizeLabel.Format(estimate?.Bytes);
        var warning = estimate?.Warning == null ? string.Empty : " · Audio estimate incomplete";
        MainFileEstimate.Text = $"Main file · {size}{warning}";
    }

    internal string? ShowProfile(
        VideoSettings video,
        VideoExtension? container,
        CropRegion? crop,
        long? sourceBitrate,
        string? sourceError
    )
    {
        CopyVideo.Content = crop == null ? "Keep as is (faster)" : $"Crop with {EditorDefaults.CropEncoder.DisplayName}";
        Encode.Content = crop == null ? "Re-encode (slower)..." : "Crop with custom settings...";
        var height = video.HeightError();
        var rate = video.FrameRateError();
        var bitrate = video.BitrateError() ?? sourceError;
        TargetRate.Text = video.BitrateKbps is int kbps ? $"Video · {kbps} kbit/s" : string.Empty;
        TargetRate.Visibility = video.BitrateKbps == null ? Visibility.Collapsed : Visibility.Visible;
        ShowError(ResolutionError, height);
        ShowError(FrameRateError, rate);
        ShowError(BitrateError, RateMode.SelectedIndex == 0 ? bitrate : null);
        ShowError(TargetError, RateMode.SelectedIndex == 1 && TargetMegabytes.Text.Length > 0 ? bitrate : null);
        var error = height ?? rate ?? bitrate;
        if (crop is { HasPixels: false })
        {
            VideoOptions.Text = "Select a larger crop area.";
            return VideoOptions.Text;
        }
        if (error != null)
        {
            VideoOptions.Text = video.Reencode ? string.Empty : "Correct the custom video settings before saving.";
            return error;
        }

        var output = crop != null && !video.Reencode ? EditorDefaults.CreateCropVideo() : video;
        VideoOptions.Text = output.Reencode && container is { } type
            ? new ContainerRules(type).EncoderError(output.Encoder) ?? VideoArguments.Build(output, sourceBitrate, crop, type)
            : VideoArguments.Build(output);
        return null;

        static void ShowError(TextBlock block, string? message)
        {
            block.Text = message ?? string.Empty;
            block.Visibility = message == null ? Visibility.Collapsed : Visibility.Visible;
        }
    }
}
