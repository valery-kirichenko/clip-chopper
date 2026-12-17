using System;
using ClipChopper.Domain;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ClipChopper.WinUIApp
{
    public sealed partial class EditMarksDialog : ContentDialog
    {
        private readonly FragmentSelection _fragment;

        internal EditMarksDialog(FragmentSelection fragment)
        {
            InitializeComponent();
            _fragment = fragment;
            StartTime.Text = FormatTime(fragment.Start);
            EndTime.Text = FormatTime(fragment.Stop);
        }

        private static string FormatTime(long ticks)
        {
            var time = TimeSpan.FromTicks(ticks);
            return FormattableString.Invariant($"{ticks / TimeSpan.TicksPerHour}:{time:mm\\:ss\\.FFFFFFF}").TrimEnd('.');
        }

        private void ApplyMarks(ContentDialog sender, ContentDialogButtonClickEventArgs args)
        {
            var error = _fragment.SetMarks(StartTime.Text, EndTime.Text);
            if (error == MarkErrorKind.None)
            {
                return;
            }

            args.Cancel = true;
            MarkError.Text = error switch
            {
                MarkErrorKind.InvalidStart => "Enter a start time such as 0:05.5.",
                MarkErrorKind.InvalidEnd => "Enter an end time such as 1:30 or a duration such as +45.",
                MarkErrorKind.Reversed => "End must be after Start.",
                _ => $"Both marks must fit within the video ({FormatTime(_fragment.Duration)}).",
            };
            MarkError.Visibility = Visibility.Visible;
        }
    }
}
