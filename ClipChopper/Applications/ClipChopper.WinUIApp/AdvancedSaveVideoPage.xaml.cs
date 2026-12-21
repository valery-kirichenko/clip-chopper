using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ClipChopper.Compression;
using ClipChopper.Configuration;
using ClipChopper.Domain;
using ClipChopper.Editing;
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
        SetValues(Resolution, VideoSettings.Heights, profile.Height);
        SetValues(FrameRate, VideoSettings.FrameRates, profile.FrameRate);
        SetValues(Bitrate, VideoSettings.BitratesKbps, profile.BitrateKbps);
        draft.Changed += (_, _) => ShowProfile(draft);
        ShowProfile(draft);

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
        Resolution.SelectionChanged += (_, _) => draft.SetVideo(draft.Settings.Video with { Height = Value(Resolution, VideoSettings.Heights) });
        FrameRate.SelectionChanged += (_, _) => draft.SetVideo(draft.Settings.Video with { FrameRate = Value(FrameRate, VideoSettings.FrameRates) });
        Bitrate.SelectionChanged += (_, _) => draft.SetVideo(draft.Settings.Video with { BitrateKbps = Value(Bitrate, VideoSettings.BitratesKbps) });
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
        "libvpx-vp9" => "VP9 (CPU)",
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

    private static void SetValues(ComboBox box, IReadOnlyList<int> values, int? selected)
    {
        box.Items.Add("Source");
        box.SelectedIndex = 0;
        foreach (var value in values)
        {
            box.Items.Add(value.ToString());
            if (selected == value)
            {
                box.SelectedIndex = box.Items.Count - 1;
            }
        }
    }

    private static int? Value(ComboBox box, IReadOnlyList<int> values)
    {
        return box.SelectedIndex > 0 ? values[box.SelectedIndex - 1] : null;
    }

    private void ShowProfile(AdvancedSaveDraft draft)
    {
        var video = draft.Settings.Video;
        try
        {
            VideoOptions.Text = video.NeedsSourceBitrate()
                ? "FFmpeg needs the source video bitrate to build these options."
                : VideoArguments.Build(video, null, null, draft.Settings.ShareExtension);
        }
        catch (InvalidOperationException error)
        {
            VideoOptions.Text = error.Message;
        }
    }
}
