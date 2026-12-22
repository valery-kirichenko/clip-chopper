using System;
using ClipChopper.Domain.Selection;
using ClipChopper.WinUIApp.Formatting;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ClipChopper.WinUIApp.Editor;

public sealed partial class EditMarksDialog : ContentDialog
{
    private readonly FragmentSelection _fragment;
    private readonly FragmentSelection _preview;

    internal EditMarksDialog(FragmentSelection fragment)
    {
        InitializeComponent();
        _fragment = fragment;
        _preview = new FragmentSelection(fragment.Duration);
        StartTime.Text = ClipTime.Format(fragment.Start, fragment.Duration);
        EndTime.Text = ClipTime.Format(fragment.Stop, fragment.Duration);
        VideoStart.Text = ClipTime.Format(0, fragment.Duration);
        VideoEnd.Text = ClipTime.Format(fragment.Duration, fragment.Duration);
        StartTime.TextChanged += TimesChanged;
        EndTime.TextChanged += TimesChanged;
        UpdatePreview();
    }

    private void TimesChanged(object sender, TextChangedEventArgs args) => UpdatePreview();

    private void UpdatePreview()
    {
        var error = _preview.SetMarks(StartTime.Text, EndTime.Text);
        IsPrimaryButtonEnabled = error == MarkErrorKind.None;
        MarkError.Visibility = IsPrimaryButtonEnabled ? Visibility.Collapsed : Visibility.Visible;
        RangePreview.Visibility = IsPrimaryButtonEnabled ? Visibility.Visible : Visibility.Collapsed;
        ResolvedEnd.Visibility = Visibility.Collapsed;
        if (!IsPrimaryButtonEnabled)
        {
            ClipDuration.Text = string.Empty;
            MarkError.Text = error switch
            {
                MarkErrorKind.InvalidStart => "Enter a start time such as 0:05.",
                MarkErrorKind.InvalidEnd => "Enter an end time such as 0:20 or +10.",
                MarkErrorKind.Reversed => "End must be after Start.",
                _ => $"Both marks must fit within the video ({VideoEnd.Text}).",
            };
            return;
        }

        BeforeClip.Width = new GridLength(_preview.Start, GridUnitType.Star);
        ClipLength.Width = new GridLength(_preview.Stop - _preview.Start, GridUnitType.Star);
        AfterClip.Width = new GridLength(_preview.Duration - _preview.Stop, GridUnitType.Star);
        var seconds = (decimal)(_preview.Stop - _preview.Start) / TimeSpan.TicksPerSecond;
        ClipDuration.Text = FormattableString.Invariant($"{seconds:0.#######} s");
        if (EndTime.Text.TrimStart().StartsWith('+'))
        {
            ResolvedEnd.Text = $"End time · {ClipTime.Format(_preview.Stop, _preview.Duration)}";
            ResolvedEnd.Visibility = Visibility.Visible;
        }
    }

    private void ApplyMarks(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        args.Cancel = _fragment.SetMarks(StartTime.Text, EndTime.Text) != MarkErrorKind.None;
    }
}
