using System;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace ClipChopper.WinUIApp
{
    public enum MarkErrorKind
    {
        None,
        InvalidStart,
        InvalidEnd,
        Reversed,
        OutsideClip,
    }

    public sealed class FragmentSelection : INotifyPropertyChanged
    {
        private long _start;
        private long _stop;
        private long _duration;

        public event PropertyChangedEventHandler? PropertyChanged;

        private void NotifyPropertyChanged([CallerMemberName] string propertyName = "")
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        public FragmentSelection(long duration)
        {
            Duration = duration;
            Start = 0;
            Stop = duration;
        }

        public MarkErrorKind SetMarks(string start, string end)
        {
            if (ParseTime(start.Trim(), duration: false) is not { } first)
            {
                return MarkErrorKind.InvalidStart;
            }

            end = end.Trim();
            var relative = end.StartsWith('+');
            if (ParseTime(relative ? end[1..] : end, relative) is not { } last)
            {
                return MarkErrorKind.InvalidEnd;
            }

            if (relative)
            {
                last += first;
            }

            if (last <= first)
            {
                return MarkErrorKind.Reversed;
            }

            if (last.Ticks > Duration)
            {
                return MarkErrorKind.OutsideClip;
            }

            // Validate both marks before changing either. The button setters can reset the other mark.
            Start = first.Ticks;
            Stop = last.Ticks;
            return MarkErrorKind.None;
        }

        private static TimeSpan? ParseTime(string text, bool duration)
        {
            // Only a relative end can omit minutes. In that case the seconds can exceed 59.
            const string clock = @"(?:[0-9]{1,3}:[0-5][0-9]|[0-9]{1,2}):[0-5][0-9]";
            const string fraction = @"(?:\.[0-9]{1,7})?";
            var format = duration && !text.Contains(':') ? @"[0-9]{1,8}" : clock;
            if (!Regex.IsMatch(text, @"\A" + format + fraction + @"\z"))
            {
                return null;
            }

            var fields = text.Split(':');
            var hours = fields.Length == 3 ? int.Parse(fields[0], CultureInfo.InvariantCulture) : 0;
            var minutes = fields.Length >= 2 ? int.Parse(fields[^2], CultureInfo.InvariantCulture) : 0;
            var seconds = decimal.Parse(fields[^1], CultureInfo.InvariantCulture);
            return new TimeSpan(hours, minutes, 0) + TimeSpan.FromTicks((long)(seconds * TimeSpan.TicksPerSecond));
        }

        public long Start
        {
            get => _start;

            set
            {
                if (value != _start)
                {
                    _start = value;

                    if (Stop <= Start)
                    {
                        Stop = Duration;
                    }
                    NotifyPropertyChanged();
                }
            }
        }

        public long Stop
        {
            get => _stop;

            set
            {
                if (value != _stop)
                {
                    _stop = value;

                    if (Start >= value)
                    {
                        Start = 0;
                    }
                    NotifyPropertyChanged();
                }
            }
        }

        public long Duration
        {
            get => _duration;
            set
            {
                _duration = value;
                if (Stop > value)
                {
                    Stop = value;
                }
                NotifyPropertyChanged();
            }
        }
    }
}
