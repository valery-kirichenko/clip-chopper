using ClipChopper.WinUIApp.CommandLine;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using ClipChopper.WinUIApp.UiTests.Tests.Cases;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Tools;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests.Editing;

[Collection("UI")]
public sealed class MarkTimeDialogTests
{
    private readonly TestClipFixture _clip;

    public MarkTimeDialogTests(TestClipFixture clip)
    {
        _clip = clip;
    }

    [UiTheory]
    [ClassData(typeof(ThemeCases))]
    public void CancelHasRoundedCornersAndKeepsTheMarks(LaunchTheme theme)
    {
        using var app = _clip.OpenInApp(new AppLaunchOptions { Theme = theme });
        app.Page.MarkRange(TestClipFixture.StartMs, TestClipFixture.EndMs);
        var original = app.Page.ReadRange();
        Assert.NotNull(original);
        Find(app, "EditMarksButton").Patterns.Invoke.Pattern.Invoke();
        var cancel = Find(app, "CloseButton");
        var start = Find(app, "StartTime");
        Retry.WhileFalse(
            () => start.Properties.HasKeyboardFocus.ValueOrDefault,
            UiTiming.Timeout,
            UiTiming.PollInterval,
            throwOnTimeout: true
        );
        start.Patterns.Value.Pattern.SetValue("0:02.5000001");
        Find(app, "EndTime").Patterns.Value.Pattern.SetValue("+3.25");
        Assert.Equal("End time · 0:05.7500001", Find(app, "ResolvedEnd").Name);
        // Wait for the WinUI opening animation before sampling the button border.
        Thread.Sleep(TimeSpan.FromMilliseconds(500));
        var bounds = cancel.BoundingRectangle;
        var window = app.Window.BoundingRectangle;
        using var capture = app.Capture($"edit-marks-{theme}");
        CloseDialog(app, cancel);
        Assert.Equal(original, app.Page.ReadRange());

        // A rounded corner shows the dialog background. A square corner shows the button border.
        const int colorTolerance = 2;
        var x = bounds.Left - window.Left;
        var y = bounds.Top - window.Top;
        var corner = capture.GetPixel(x, y);
        var outside = capture.GetPixel(x - 2, y);
        var edge = capture.GetPixel(x + bounds.Width / 2, y);
        var samples = $"{theme} Cancel at {bounds}: background {outside}, corner {corner}, border {edge}.";
        Assert.True(RangeProbe.AreClose(outside, corner, colorTolerance), samples);
        Assert.False(RangeProbe.AreClose(edge, corner, colorTolerance), samples);
    }

    [UiFact]
    public void KeepsTheOldMarksUntilTheUserCorrectsTheEnd()
    {
        using var app = _clip.OpenInApp();
        app.Page.MarkRange(2000, 7000);
        var original = app.Page.ReadRange();
        Assert.NotNull(original);
        Find(app, "EditMarksButton").Patterns.Invoke.Pattern.Invoke();
        var end = Find(app, "EndTime");
        var apply = Find(app, "PrimaryButton");
        Assert.True(end.Properties.IsKeyboardFocusable.Value);
        end.Patterns.Value.Pattern.SetValue("0:01");
        Assert.Equal("End must be after Start.", Find(app, "MarkError").Name);
        Assert.False(apply.IsEnabled);
        Assert.Equal(original, app.Page.ReadRange());

        end.Patterns.Value.Pattern.SetValue("+3.25");
        Assert.Equal("End time · 0:05.25", Find(app, "ResolvedEnd").Name);
        Find(app, "StartTime").Patterns.Value.Pattern.SetValue("0:02.5");
        Retry.WhileFalse(
            () => Find(app, "ResolvedEnd").Name == "End time · 0:05.75",
            UiTiming.Timeout,
            UiTiming.PollInterval,
            throwOnTimeout: true
        );
        Assert.Equal("3.25 s", Find(app, "ClipDuration").Name);
        Assert.Equal(original, app.Page.ReadRange());
        Assert.True(apply.IsEnabled);
        CloseDialog(app, apply);
        var expected = new MarkedRange(2500, 5750);
        Retry.WhileFalse(() => app.Page.ReadRange() == expected, UiTiming.Timeout, UiTiming.PollInterval);
        Assert.Equal(expected, app.Page.ReadRange());
        Assert.Equal("Selection   0:02.5 – 0:05.75", app.Page.SelectionLabel.Name);
    }

    [UiFact]
    public void OneHourRecordingShowsHoursEvenNearTheStart()
    {
        using var folder = new TestSettingsFolder();
        var path = TestClipFixture.CreateClockVideo(folder.Path, hours: 1);
        using var app = ClipChopperApp.Launch(new AppLaunchOptions { OpenFile = path });
        app.Page.WaitUntilOpened(UiTiming.Timeout);
        app.Page.SeekTo(2500);
        app.Page.MarkStart(2500);

        Assert.Equal("1:00:00", app.Page.DurationText.Name);
        Assert.Equal("0:00:02.5", app.Page.CurrentTimeText.Name);
        Find(app, "EditMarksButton").Patterns.Invoke.Pattern.Invoke();
        Assert.Equal("0:00:02.5", Find(app, "StartTime").Patterns.Value.Pattern.Value.Value);
        Assert.Equal("1:00:00", Find(app, "EndTime").Patterns.Value.Pattern.Value.Value);
        const string lastTick = "0:59:59.9999999";
        Find(app, "EndTime").Patterns.Value.Pattern.SetValue(lastTick);
        CloseDialog(app, Find(app, "PrimaryButton"));
        Assert.EndsWith(lastTick, app.Page.SelectionLabel.Name);
    }

    [UiFact]
    public void DurationDoesNotWrapAfterMidnight()
    {
        using var folder = new TestSettingsFolder();
        var path = TestClipFixture.CreateClockVideo(folder.Path, hours: 25);
        using var app = ClipChopperApp.Launch(new AppLaunchOptions { OpenFile = path });
        app.Page.WaitUntilOpened(UiTiming.Timeout);

        Assert.Equal("25:00:00", app.Page.DurationText.Name);
        Find(app, "EditMarksButton").Patterns.Invoke.Pattern.Invoke();
        Assert.Equal("25:00:00", Find(app, "EndTime").Patterns.Value.Pattern.Value.Value);
        CloseDialog(app, Find(app, "CloseButton"));
    }

    [UiFact]
    public void ShowsTheSameFractionInThePlayerAndDialogAndKeepsExactMarksOnApply()
    {
        using var app = _clip.OpenInApp();
        app.Page.SeekTo(2500);
        app.Page.MarkStart(2500);
        Assert.Equal("0:02.5", app.Page.CurrentTimeText.Name);
        Find(app, "EditMarksButton").Patterns.Invoke.Pattern.Invoke();
        var start = Find(app, "StartTime").Patterns.Value.Pattern;
        Assert.Equal(app.Page.CurrentTimeText.Name, start.Value.Value);
        const string first = "0:02.5000001";
        const string last = "0:05.9999999";
        start.SetValue(first);
        Find(app, "EndTime").Patterns.Value.Pattern.SetValue(last);
        CloseDialog(app, Find(app, "PrimaryButton"));
        var selection = $"Selection   {first} – {last}";
        Assert.Equal(selection, app.Page.SelectionLabel.Name);

        Find(app, "EditMarksButton").Patterns.Invoke.Pattern.Invoke();
        Assert.Equal(first, Find(app, "StartTime").Patterns.Value.Pattern.Value.Value);
        Assert.Equal(last, Find(app, "EndTime").Patterns.Value.Pattern.Value.Value);
        CloseDialog(app, Find(app, "PrimaryButton"));
        Assert.Equal(selection, app.Page.SelectionLabel.Name);
    }

    private static void CloseDialog(ClipChopperApp app, AutomationElement button)
    {
        button.Patterns.Invoke.Pattern.Invoke();
        Retry.WhileTrue(
            () => app.Window.FindFirstDescendant(factory => factory.ByAutomationId("EndTime")) != null,
            UiTiming.Timeout,
            UiTiming.PollInterval,
            throwOnTimeout: true
        );
    }

    private static AutomationElement Find(ClipChopperApp app, string id)
    {
        return Retry.WhileNull(
            () => app.Window.FindFirstDescendant(factory => factory.ByAutomationId(id)),
            UiTiming.Timeout,
            UiTiming.PollInterval
        ).Result ?? throw new TimeoutException($"Missing control: {id}.");
    }
}
