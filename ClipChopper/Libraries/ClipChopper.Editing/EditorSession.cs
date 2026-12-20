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

    public bool SeekPrecisely(TimeSpan duration) =>
        Settings.PreciseSeeking == SeekingMode.Always || _shiftHeld ||
        duration > TimeSpan.Zero && duration < TimeSpan.FromSeconds(EditorDefaults.ShortClipSeconds);
}
