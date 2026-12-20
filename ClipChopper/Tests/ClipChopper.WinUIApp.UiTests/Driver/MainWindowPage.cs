using System.Globalization;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Tools;
using FlaUI.UIA3;

namespace ClipChopper.WinUIApp.UiTests.Driver;

public sealed class MainWindowPage
{
    public const int FrameToleranceMs = 34;

    private readonly Window _window;
    private readonly UIA3Automation _automation;

    public MainWindowPage(Window window, UIA3Automation automation)
    {
        _window = window;
        _automation = automation;
    }

    public AutomationElement PlayButton => Find("PlayButton");

    public AutomationElement StartFragmentButton => Find("StartFragmentButton");

    public AutomationElement EndFragmentButton => Find("EndFragmentButton");

    public AutomationElement CropButton => Find("CropButton");

    public AutomationElement DirectoryList => Find("DirectoryList");

    public AutomationElement AudioTrackSelector => Find("AudioTrackSelector");

    public AutomationElement SeekSlider => Find("SeekSlider");

    public AutomationElement SelectionLabel => Find("SelectionLabel");

    public AutomationElement VolumeSlider => Find("VolumeSlider");

    public AutomationElement CurrentTimeText => Find("CurrentTimeText");

    public AutomationElement DurationText => Find("DurationText");

    public AutomationElement OpenFolderButton => FindByName("Open Folder", ControlType.Button);

    public AutomationElement SortButton => FindByName("Sort", ControlType.Button);

    public AutomationElement MoreButton => Find("MoreButton");

    public AutomationElement TakeSnapshotButton => Find("TakeSnapshotButton");

    public AutomationElement SaveButton => Find("SaveButton");

    public AutomationElement SaveMenuButton => Find("SaveMenuButton");

    /// <summary>
    /// Waits until the play button is enabled and the slider shows the marked range of the new video.
    /// </summary>
    public void WaitUntilOpened(TimeSpan timeout)
    {
        var opened = Retry.WhileFalse(IsOpened, timeout, UiTiming.PollInterval, throwOnTimeout: false, ignoreException: true);
        if (!opened.Result)
        {
            throw new TimeoutException("The video did not open: the play button stayed disabled or the range is not set.", opened.LastException);
        }
    }

    /// <summary>
    /// Waits until the play button is enabled. It does not need the marked range.
    /// </summary>
    public void WaitUntilPlayable(TimeSpan timeout)
    {
        var playable = Retry.WhileFalse(() => PlayButton.IsEnabled, timeout, UiTiming.PollInterval, throwOnTimeout: false, ignoreException: true);
        if (!playable.Result)
        {
            throw new TimeoutException("The video did not open: the play button stayed disabled.", playable.LastException);
        }
    }

    /// <summary>
    /// Waits until the play button and the audio track selector are enabled.
    /// The wait times out for a clip without audio.
    /// </summary>
    public void WaitUntilAudioTracksLoaded(TimeSpan timeout)
    {
        var loaded = Retry.WhileFalse(() => PlayButton.IsEnabled && AudioTrackSelector.IsEnabled, timeout, UiTiming.PollInterval, throwOnTimeout: false, ignoreException: true);
        if (!loaded.Result)
        {
            throw new TimeoutException("The video did not open: the play button or the audio track selector stayed disabled.", loaded.LastException);
        }
    }

    public void SeekTo(int ms)
    {
        var slider = SeekSlider.Patterns.RangeValue.Pattern;
        var expected = TimeSpan.FromMilliseconds(ms);
        slider.SetValue(ms);
        var reached = Retry.WhileFalse(
            () => Math.Abs(slider.Value.Value - ms) <= FrameToleranceMs && ReadPosition() == expected,
            UiTiming.Timeout,
            UiTiming.PollInterval,
            throwOnTimeout: false,
            ignoreException: true
        );
        if (!reached.Result)
        {
            throw new TimeoutException($"The player did not reach {expected}. Time text: {CurrentTimeText.Name}.", reached.LastException);
        }
    }

    private TimeSpan? ReadPosition()
    {
        var text = CurrentTimeText.Name;
        var fields = text.Split(':');
        if (fields.Length is not (2 or 3) ||
            !int.TryParse(fields[^2], out var minutes) ||
            !decimal.TryParse(fields[^1], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var seconds))
        {
            return null;
        }

        var hours = 0;
        if (fields.Length == 3 && !int.TryParse(fields[0], out hours))
        {
            return null;
        }
        return new TimeSpan(hours, minutes, 0) + TimeSpan.FromTicks((long)(seconds * TimeSpan.TicksPerSecond));
    }

    public void MarkStart(int expectedMs)
    {
        Mark(RangeEdge.Start, expectedMs);
    }

    public void MarkEnd(int expectedMs)
    {
        Mark(RangeEdge.Stop, expectedMs);
    }

    public void MarkRange(int startMs, int endMs)
    {
        SeekTo(startMs);
        MarkStart(startMs);
        SeekTo(endMs);
        MarkEnd(endMs);
    }

    public void SelectFile(string name)
    {
        FindByName(name, ControlType.ListItem).Patterns.SelectionItem.Pattern.Select();
    }

    public void WaitForFileOrder(params string[] expected)
    {
        var files = _automation.ConditionFactory.ByControlType(ControlType.ListItem);
        string[] actual = [];
        var ready = Retry.WhileFalse(
            () =>
            {
                actual = DirectoryList.FindAllDescendants(files).Select(item => item.Name).ToArray();
                return actual.SequenceEqual(expected);
            },
            UiTiming.Timeout,
            UiTiming.PollInterval,
            throwOnTimeout: false,
            ignoreException: true
        );
        if (!ready.Result)
        {
            throw new TimeoutException($"Expected {string.Join(", ", expected)}. The list showed {string.Join(", ", actual)}.", ready.LastException);
        }
    }

    public MainWindowState ReadState()
    {
        var range = SeekSlider.Patterns.RangeValue.Pattern;
        var selected = DirectoryList
            .FindAllDescendants(_automation.ConditionFactory.ByControlType(ControlType.ListItem))
            .FirstOrDefault(item => item.Patterns.SelectionItem.Pattern.IsSelected.Value);

        return new MainWindowState(
            _window.Title,
            PlayButton.IsEnabled,
            CurrentTimeText.Name,
            DurationText.Name,
            range.Value.Value,
            range.Maximum.Value,
            CropButton.Patterns.Toggle.Pattern.ToggleState.Value == ToggleState.On,
            selected?.Name,
            AudioTrackSelector.IsEnabled,
            ReadRange()
        );
    }

    public AutomationElement FindPickerButton(PickerButton picker)
    {
        return picker switch
        {
            PickerButton.OpenFolder => OpenFolderButton,
            PickerButton.TakeSnapshot => TakeSnapshotButton,
            _ => throw new ArgumentOutOfRangeException(nameof(picker), picker, null),
        };
    }

    public MarkedRange? ReadRange()
    {
        return MarkedRange.Parse(SeekSlider.Properties.ItemStatus.ValueOrDefault);
    }

    public bool IsMuted()
    {
        var status = VolumeSlider.Properties.ItemStatus.ValueOrDefault;
        return status switch
        {
            "Muted" => true,
            "NotMuted" => false,
            _ => throw new InvalidOperationException($"The volume slider shows no mute state. ItemStatus: '{status}'."),
        };
    }

    private void Mark(RangeEdge edge, int expectedMs)
    {
        var buttonId = edge == RangeEdge.Start ? "StartFragmentButton" : "EndFragmentButton";
        var invoked = Retry.WhileException(() => Find(buttonId).Patterns.Invoke.Pattern.Invoke(), UiTiming.Timeout, UiTiming.PollInterval);
        if (!invoked.Success)
        {
            throw new TimeoutException($"Cannot invoke '{buttonId}'.", invoked.LastException);
        }

        var marked = Retry.WhileFalse(() => IsMarkedAt(edge, expectedMs), UiTiming.Timeout, UiTiming.PollInterval, throwOnTimeout: false, ignoreException: true);
        if (!marked.Result)
        {
            throw new TimeoutException($"The {edge} mark did not reach {expectedMs}. Range: {DescribeRange()}.", marked.LastException);
        }
    }

    private string DescribeRange()
    {
        try
        {
            return ReadRange()?.ToString() ?? "not set";
        }
        catch (Exception)
        {
            return "unknown";
        }
    }

    private bool IsOpened()
    {
        return PlayButton.IsEnabled && ReadRange() != null;
    }

    private bool IsMarkedAt(RangeEdge edge, int expectedMs)
    {
        return ReadRange() is { } range && Math.Abs(range[edge] - expectedMs) <= FrameToleranceMs;
    }

    private AutomationElement FindByName(string name, ControlType controlType)
    {
        var condition = _automation.ConditionFactory.ByName(name).And(_automation.ConditionFactory.ByControlType(controlType));
        return _window.FindFirstDescendant(condition)
            ?? throw new InvalidOperationException($"Control '{name}' was not found.");
    }

    private AutomationElement Find(string automationId)
    {
        return _window.FindFirstDescendant(_automation.ConditionFactory.ByAutomationId(automationId))
            ?? throw new InvalidOperationException($"Control '{automationId}' was not found.");
    }
}
