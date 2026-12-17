using ClipChopper.Domain;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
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

    [Theory]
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

    [UiFact]
    public void KeepsTheOldMarksUntilTheUserCorrectsTheEnd()
    {
        using var app = _clip.OpenInApp();
        app.Page.MarkRange(2000, 7000);
        var original = app.Page.ReadRange();
        Assert.NotNull(original);
        Find("EditMarksButton").Patterns.Invoke.Pattern.Invoke();
        Find("EndTime").Patterns.Value.Pattern.SetValue("0:01");
        Find("PrimaryButton").Patterns.Invoke.Pattern.Invoke();

        Assert.False(string.IsNullOrWhiteSpace(Find("MarkError").Name));
        Assert.Equal(original, app.Page.ReadRange());

        Find("EndTime").Patterns.Value.Pattern.SetValue("+3.25");
        Find("PrimaryButton").Patterns.Invoke.Pattern.Invoke();
        var expected = new MarkedRange(original.StartMs, original.StartMs + 3250);
        Retry.WhileFalse(() => app.Page.ReadRange() == expected, UiTiming.Timeout, UiTiming.PollInterval);
        Assert.Equal(expected, app.Page.ReadRange());

        AutomationElement Find(string id)
        {
            return Retry.WhileNull(
                () => app.Window.FindFirstDescendant(factory => factory.ByAutomationId(id)),
                UiTiming.Timeout,
                UiTiming.PollInterval
            ).Result ?? throw new TimeoutException($"Missing control: {id}.");
        }
    }
}
