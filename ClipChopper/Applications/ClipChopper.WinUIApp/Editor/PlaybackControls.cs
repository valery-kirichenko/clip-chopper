using System;
using ClipChopper.Domain.Selection;
using ClipChopper.Editing.Playback;
using FlyleafLib.MediaPlayer;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace ClipChopper.WinUIApp.Editor;

internal sealed class PlaybackControls(bool silent, bool exposeRange)
{
    public int StartupVolume(int savedVolume) => silent ? 0 : savedVolume;

    public void ConfigureVolume(Player player, Slider slider)
    {
        if (!silent)
        {
            slider.PointerWheelChanged += (_, args) =>
            {
                var delta = args.GetCurrentPoint(slider).Properties.MouseWheelDelta;
                player.Audio.Volume = EditorSession.ScrollVolume(player.Audio.Volume, delta, player.Config.Audio.VolumeMax);
            };
            return;
        }

        // Keep the normal track colors, but disconnect the slider from the player.
        slider.ClearValue(Slider.ValueProperty);
        slider.IsHitTestVisible = false;
        UpdateVolumeStatus(player, slider);
        var queue = slider.DispatcherQueue;
        player.Audio.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(player.Audio.Mute) or nameof(player.Audio.Volume))
            {
                queue.TryEnqueue(() => UpdateVolumeStatus(player, slider));
            }
        };
    }

    public void UpdateVolumeStatus(Player player, Slider slider)
    {
        if (silent)
        {
            var muted = player.Audio.Mute || player.Audio.Volume == 0;
            AutomationProperties.SetItemStatus(slider, muted ? "Muted" : "NotMuted");
        }
    }

    public void UpdateRangeStatus(Slider slider, FragmentSelection? range)
    {
        if (!exposeRange)
        {
            return;
        }

        if (range == null)
        {
            AutomationProperties.SetItemStatus(slider, string.Empty);
            return;
        }

        var startMs = (int)(range.Start / TimeSpan.TicksPerMillisecond);
        var stopMs = (int)(range.Stop / TimeSpan.TicksPerMillisecond);
        AutomationProperties.SetItemStatus(slider, FormattableString.Invariant($"start={startMs};stop={stopMs}"));
    }
}
