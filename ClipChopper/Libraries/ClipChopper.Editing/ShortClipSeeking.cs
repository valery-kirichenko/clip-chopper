using System;
using ClipChopper.Configuration;

namespace ClipChopper.Editing
{
    public sealed class ShortClipSeeking
    {
        private bool _automatic;

        public bool Apply(TimeSpan duration, bool enabled)
        {
            var seconds = duration.Ticks / TimeSpan.TicksPerSecond;
            if (seconds < EditorDefaults.ShortClipSeconds && !enabled)
            {
                _automatic = true;
                return true;
            }
            if (seconds > EditorDefaults.ShortClipSeconds && _automatic)
            {
                _automatic = false;
                return false;
            }
            return enabled;
        }
    }
}
