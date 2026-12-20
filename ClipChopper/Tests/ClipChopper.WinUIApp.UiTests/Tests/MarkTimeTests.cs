using System.Xml.Linq;
using ClipChopper.Domain;
using ClipChopper.WinUIApp.CommandLine;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using ClipChopper.WinUIApp.UiTests.Tests.Cases;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Tools;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests;

public sealed class MarkTimeTests
{
    private readonly FragmentSelection _clip = new(TimeSpan.FromHours(2).Ticks);

    public MarkTimeTests()
    {
    }

    [Fact]
    public void UsesTheRecordingLengthToChooseTheClock()
    {
        const long hour = TimeSpan.TicksPerHour;
        const long position = 65 * TimeSpan.TicksPerSecond + TimeSpan.TicksPerSecond / 2;
        Assert.Equal("1:05.5", ClipTime.Format(position, hour - 1));
        Assert.Equal("59:59.9999999", ClipTime.Format(hour - 1, hour - 1));
        Assert.Equal("0:01:05.5", ClipTime.Format(position, hour));
        Assert.Equal("1:00:00", ClipTime.Format(hour, hour));
        Assert.Equal("25:00:00", ClipTime.Format(25 * hour, 25 * hour));
    }

    [Theory]
    [InlineData(59)]
    [InlineData(60)]
    public void ApplyWithoutEditsKeepsEveryTick(int minutes)
    {
        var clip = new FragmentSelection(TimeSpan.FromMinutes(minutes).Ticks)
        {
            Start = 1,
            Stop = TimeSpan.TicksPerMinute - 1,
        };
        var start = ClipTime.Format(clip.Start, clip.Duration);
        var end = ClipTime.Format(clip.Stop, clip.Duration);

        Assert.Equal(MarkErrorKind.None, clip.SetMarks(start, end));
        Assert.Equal(1, clip.Start);
        Assert.Equal(TimeSpan.TicksPerMinute - 1, clip.Stop);
    }

    [Fact]
    public void DialogUsesApplyAsTheDefaultAndCancelAsTheCloseAction()
    {
        // The hidden driver cannot send keys. Check the native ContentDialog keyboard actions.
        var path = Path.Combine(TestPaths.TestProjectDir, "..", "..", "Applications", "ClipChopper.WinUIApp", "EditMarksDialog.xaml");
        var dialog = XDocument.Load(path).Root;
        Assert.NotNull(dialog);
        Assert.Equal("Primary", dialog.Attribute("DefaultButton")?.Value);
        Assert.Equal("Apply", dialog.Attribute("PrimaryButtonText")?.Value);
        Assert.Equal("Cancel", dialog.Attribute("CloseButtonText")?.Value);
    }

    [Theory]
    [InlineData("1:05", "+10", 65000, 75000)]
    [InlineData("1:05.5", "+1:10", 65500, 135500)]
    [InlineData("1:02:30", "+45", 3750000, 3795000)]
    [InlineData("0:01.25", "01:30", 1250, 90000)]
    [InlineData("1:01:02.03", "1:03:04.567", 3662030, 3784567)]
    [InlineData("02:05", "+45", 125000, 170000)]
    [InlineData("1:00.5", "+1:10.25", 60500, 130750)]
    [InlineData("0:00", "+90", 0, 90000)]
    [InlineData("1:59:55", "+5", 7195000, 7200000)]
    public void SetsBothMarks(string start, string end, int startMs, int stopMs)
    {
        Assert.Equal(MarkErrorKind.None, _clip.SetMarks(start, end));
        Assert.Equal(TimeSpan.FromMilliseconds(startMs).Ticks, _clip.Start);
        Assert.Equal(TimeSpan.FromMilliseconds(stopMs).Ticks, _clip.Stop);
    }

    [Theory]
    [InlineData("+20", "2:00", MarkErrorKind.InvalidStart)]
    [InlineData("1:60", "4:00", MarkErrorKind.InvalidStart)]
    [InlineData("0:70:10", "1:50:00", MarkErrorKind.InvalidStart)]
    [InlineData("0:01", "30", MarkErrorKind.InvalidEnd)]
    [InlineData("0:01", "+", MarkErrorKind.InvalidEnd)]
    [InlineData("0:01", "1:23.", MarkErrorKind.InvalidEnd)]
    [InlineData("0:01", "0:01", MarkErrorKind.Reversed)]
    [InlineData("0:05", "0:04", MarkErrorKind.Reversed)]
    [InlineData("1:59:59", "+1.001", MarkErrorKind.OutsideClip)]
    [InlineData("0:10", "2:00:00.001", MarkErrorKind.OutsideClip)]
    public void RejectsBothEditsOnAnInvalidRange(string start, string end, MarkErrorKind error)
    {
        _clip.Start = TimeSpan.FromSeconds(2).Ticks;
        _clip.Stop = TimeSpan.FromSeconds(7).Ticks;
        var original = (_clip.Start, _clip.Stop);

        Assert.Equal(error, _clip.SetMarks(start, end));
        Assert.Equal(original, (_clip.Start, _clip.Stop));
    }
}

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
        var path = TestClipFixture.CreateOneHourVideo(folder.Path);
        using var app = ClipChopperApp.Launch(new AppLaunchOptions { OpenFile = path });
        app.Page.WaitUntilOpened(UiTiming.Timeout);
        app.Page.SeekTo(2500);
        app.Page.MarkStart(2500);

        Assert.Equal("1:00:00", app.Page.DurationText.Name);
        Assert.Equal("0:00:02.5", app.Page.CurrentTimeText.Name);
        Find(app, "EditMarksButton").Patterns.Invoke.Pattern.Invoke();
        Assert.Equal("0:00:02.5", Find(app, "StartTime").Patterns.Value.Pattern.Value.Value);
        Assert.Equal("1:00:00", Find(app, "EndTime").Patterns.Value.Pattern.Value.Value);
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
