using System;
using ClipChopper.Configuration;

namespace ClipChopper.Editing;

public sealed class EditorSession(EditorSettings settings, SettingsFile file)
{
    private bool _shiftHeld;

    public EditorSettings Settings { get; private set; } = settings;

    public bool TrySave(EditorSettings changes)
    {
        if (changes == Settings)
        {
            return true;
        }

        if (!file.TrySaveEditor(changes))
        {
            return false;
        }

        Settings = changes;
        return true;
    }

    public void ApplyDefaults(EditorSettings defaults)
    {
        Settings = defaults;
        _shiftHeld = false;
    }

    public void SetShift(bool held) => _shiftHeld = held;

    public void Deactivate() => _shiftHeld = false;

    // The startup volume limit does not apply. During playback the wheel can amplify up to the player maximum.
    public static int ScrollVolume(int volume, int wheelDelta, int maximum) =>
        Math.Max(Math.Min(volume + wheelDelta / EditorDefaults.WheelDeltaPerVolumeStep, maximum), 0);

    public bool SeekPrecisely(TimeSpan duration) =>
        Settings.PreciseSeeking == SeekingMode.Always || _shiftHeld ||
        duration > TimeSpan.Zero && duration < TimeSpan.FromSeconds(EditorDefaults.ShortClipSeconds);
}
