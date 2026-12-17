using System.Drawing;
using ClipChopper.WinUIApp.UiTests.Platform;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Tools;

namespace ClipChopper.WinUIApp.UiTests.Driver;

public sealed class AdvancedSavePage
{
    public AdvancedSavePage(Window window)
    {
        Window = window;
        Handle = window.Properties.NativeWindowHandle.Value;
    }

    private Window Window { get; }

    public IntPtr Handle { get; }

    public Rectangle Bounds => Window.BoundingRectangle;

    public bool IsMinimized => WindowStyleReader.IsMinimized(Handle);

    public bool HasSaveButton => Window.FindFirstDescendant(factory => factory.ByName("Save").And(factory.ByControlType(ControlType.Button))) != null;

    public Rectangle MoveTo(Point location)
    {
        Window.Patterns.Transform.Pattern.Move(location.X, location.Y);
        return Bounds;
    }

    public void Minimize()
    {
        var minimize = Window.FindFirstDescendant(factory => factory.ByAutomationId("Minimize"))
            ?? throw new InvalidOperationException("The window has no Minimize button.");
        minimize.Patterns.Invoke.Pattern.Invoke();
        Retry.WhileFalse(() => IsMinimized, UiTiming.Timeout, UiTiming.PollInterval, throwOnTimeout: true);
    }

    public void SelectTab(string name)
    {
        Find(name, ControlType.TabItem).Patterns.SelectionItem.Pattern.Select();
    }

    public bool ShowsOnlyHeading(string expected, string previous)
    {
        var heading = Find(expected, ControlType.Text);
        return !heading.IsOffscreen && Window.FindFirstDescendant(factory => factory.ByName(previous)) == null;
    }

    public void ToggleAllTracks()
    {
        Find("Select all", ControlType.CheckBox).Patterns.Toggle.Pattern.Toggle();
    }

    public bool IsFirstTrackSelected()
    {
        var tracks = Window.FindFirstDescendant(factory => factory.ByAutomationId("Tracks"))
            ?? throw new InvalidOperationException("The audio track list is missing.");
        var track = tracks.FindFirstDescendant(factory => factory.ByControlType(ControlType.ListItem))
            ?? throw new InvalidOperationException("The audio track list is empty.");
        return track.Patterns.SelectionItem.Pattern.IsSelected.Value;
    }

    public bool HasControl(string automationId)
    {
        return Retry.WhileNull(
            () => Window.FindFirstDescendant(factory => factory.ByAutomationId(automationId)),
            UiTiming.Timeout,
            UiTiming.PollInterval,
            throwOnTimeout: false
        ).Result?.IsEnabled == true;
    }

    public void SelectVideoValue(string automationId, string value)
    {
        var box = VideoControl(automationId);
        box.Patterns.ExpandCollapse.Pattern.Expand();
        var item = Retry.WhileNull(
            () => box.FindFirstDescendant(factory => factory.ByName(value).And(factory.ByControlType(ControlType.ListItem))),
            UiTiming.Timeout,
            UiTiming.PollInterval,
            throwOnTimeout: false
        ).Result ?? throw new TimeoutException($"{automationId} did not offer '{value}'.");
        item.Patterns.SelectionItem.Pattern.Select();
    }

    public string SelectedVideoValue(string automationId)
    {
        return VideoControl(automationId).Patterns.Selection.Pattern.Selection.Value.Single().Name;
    }

    public string VideoOptions => VideoControl("VideoOptions").Name;

    private AutomationElement VideoControl(string automationId)
    {
        return Window.FindFirstDescendant(factory => factory.ByAutomationId(automationId))
            ?? throw new InvalidOperationException($"Missing video control {automationId}.");
    }

    public void SelectOption(string name)
    {
        Find(name, ControlType.RadioButton).Patterns.SelectionItem.Pattern.Select();
    }

    public bool IsFileTypeSelected(string name)
    {
        return Find(name, ControlType.RadioButton).Patterns.SelectionItem.Pattern.IsSelected.Value;
    }

    public void Close()
    {
        ClipChopperApp.InvokeCloseButton(Window);
        var closed = Retry.WhileFalse(() => !OwnedDialogFinder.IsOpen(Handle), UiTiming.Timeout, UiTiming.PollInterval, throwOnTimeout: false);
        if (!closed.Result)
        {
            throw new TimeoutException("The Advanced Save window did not close.");
        }
    }

    private AutomationElement Find(string name, ControlType type)
    {
        var found = Retry.WhileNull(
            () => Window.FindFirstDescendant(factory => factory.ByName(name).And(factory.ByControlType(type))),
            UiTiming.Timeout,
            UiTiming.PollInterval,
            throwOnTimeout: false,
            ignoreException: true
        );
        return found.Result ?? throw new TimeoutException($"Advanced Save did not show '{name}'.", found.LastException);
    }
}
