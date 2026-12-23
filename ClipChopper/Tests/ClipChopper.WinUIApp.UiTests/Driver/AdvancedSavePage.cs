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

    public bool ShowsSaveStatus => Window.FindFirstDescendant(f => f.ByAutomationId("SaveStatus")) is { IsOffscreen: false };

    public bool HasSaveButton => Window.FindFirstDescendant(factory => factory.ByName("Save").And(factory.ByControlType(ControlType.Button))) != null;

    public void SaveAsDefault()
    {
        TrySaveAsDefault();
        var status = WaitForText("SaveStatus");
        if (status != "Quick Save defaults saved.")
        {
            throw new InvalidOperationException(status);
        }
    }

    public void Save()
    {
        TrySave();
        WaitForClose();
    }

    public void TrySave() => VideoControl("SaveOnce").Patterns.Invoke.Pattern.Invoke();

    public void Cancel()
    {
        VideoControl("Cancel").Patterns.Invoke.Pattern.Invoke();
        WaitForClose();
    }

    public void TrySaveAsDefault() => VideoControl("SaveDefault").Patterns.Invoke.Pattern.Invoke();

    public void RefreshPreview() => VideoControl("RefreshPreview").Patterns.Invoke.Pattern.Invoke();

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

    internal AutomationElement ChooseFolderButton => Find("Browse…", ControlType.Button);

    public void SelectFolder(string label) => SelectVideoValue("FolderChoices", label);

    public void WaitForRecentFolder(string path)
    {
        Retry.WhileFalse(
            () => SelectedVideoValue("FolderChoices") == $"Recent · {path}",
            UiTiming.Timeout,
            UiTiming.PollInterval,
            throwOnTimeout: true,
            ignoreException: true
        );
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

    public bool ShowsTracks => Window.FindFirstDescendant(factory => factory.ByAutomationId("Tracks")) is { IsOffscreen: false };

    public void ToggleAllTracks()
    {
        Find("Select all", ControlType.CheckBox).Patterns.Toggle.Pattern.Toggle();
    }

    public bool[] SelectedTracks(int count)
    {
        return AudioTracks(count).Select(track => track.Patterns.SelectionItem.Pattern.IsSelected.Value).ToArray();
    }

    public void SelectTrack(int index, int count)
    {
        AudioTracks(count)[index].Patterns.SelectionItem.Pattern.Select();
    }

    public void AddTrack(int index, int count)
    {
        AudioTracks(count)[index].Patterns.SelectionItem.Pattern.AddToSelection();
    }

    public void Capture(string name)
    {
        // Let the tab indicator and list items finish their transitions.
        Thread.Sleep(TimeSpan.FromMilliseconds(500));
        using var bitmap = WindowCapture.Print(Handle, Bounds.Size);
        ClipChopperApp.Save(bitmap, name);
    }

    private AutomationElement[] AudioTracks(int count)
    {
        AutomationElement[] items = [];
        Retry.WhileFalse(
            () =>
            {
                var list = Window.FindFirstDescendant(factory => factory.ByAutomationId("Tracks"));
                items = list?.FindAllDescendants(factory => factory.ByControlType(ControlType.ListItem)) ?? [];
                return items.Length == count;
            },
            UiTiming.Timeout,
            UiTiming.PollInterval,
            throwOnTimeout: true
        );
        return items;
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

    public void ShowCommands()
    {
        VideoControl("ShowCommands").Patterns.ExpandCollapse.Pattern.Expand();
        WaitForText("Commands");
        var scroll = VideoControl("PageScroll").Patterns.Scroll.Pattern;
        if (scroll.VerticallyScrollable.Value)
        {
            scroll.SetScrollPercent(-1, 100);
        }
    }

    public string WaitForText(string id)
    {
        return Retry.WhileNull(
            () =>
            {
                var name = Window.FindFirstDescendant(factory => factory.ByAutomationId(id))?.Properties.Name.ValueOrDefault;
                return string.IsNullOrWhiteSpace(name) ? null : name;
            },
            UiTiming.Timeout, UiTiming.PollInterval, throwOnTimeout: true
        ).Result!;
    }

    public bool CanPreview => Find("Preview", ControlType.TabItem).IsEnabled;

    public bool HasSaveMessage => Window.FindFirstDescendant(f => f.ByAutomationId("SaveStatus")) is { IsOffscreen: false };

    public void OpenSuggestions(string id) => VideoControl(id + "Choices").Patterns.Invoke.Pattern.Invoke();

    public void SelectVideoValue(string automationId, string value)
    {
        var box = VideoControl(automationId);
        if (box.ControlType == ControlType.Edit)
        {
            box.Patterns.Value.Pattern.SetValue(value);
            return;
        }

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
        var box = VideoControl(automationId);
        return box.ControlType == ControlType.Edit
            ? box.Patterns.Value.Pattern.Value.Value
            : box.Patterns.Selection.Pattern.Selection.Value.Single().Name;
    }

    public void ResetTrimName() => VideoControl("ResetTrimName").Patterns.Invoke.Pattern.Invoke();

    public void ToggleSeparateFile() => VideoControl("SeparateFile").Patterns.Toggle.Pattern.Toggle();

    public bool ShowsControl(string id) =>
        Window.FindFirstDescendant(factory => factory.ByAutomationId(id)) is { IsOffscreen: false };

    public string TrimHint => VideoControl("TrimHint").Name;

    public string ShareHint => VideoControl("ShareHint").Name;

    public string VideoOptions => VideoControl("VideoOptions").Name;

    public string WaitForEncoderCheck()
    {
        Retry.WhileFalse(
            () => VideoControl("RecheckEncoders").IsEnabled,
            UiTiming.Timeout,
            UiTiming.PollInterval,
            throwOnTimeout: true
        );
        return VideoControl("EncoderStatus").Name;
    }

    public void RecheckEncoders() => VideoControl("RecheckEncoders").Patterns.Invoke.Pattern.Invoke();

    private AutomationElement VideoControl(string automationId)
    {
        return Window.FindFirstDescendant(factory => factory.ByAutomationId(automationId))
            ?? throw new InvalidOperationException($"Missing video control {automationId}.");
    }

    public void SelectOption(string name)
    {
        Find(name, ControlType.RadioButton).Patterns.SelectionItem.Pattern.Select();
    }

    public bool IsOptionSelected(string name)
    {
        return Find(name, ControlType.RadioButton).Patterns.SelectionItem.Pattern.IsSelected.Value;
    }

    public void Close()
    {
        ClipChopperApp.InvokeCloseButton(Window);
        WaitForClose();
    }

    private void WaitForClose()
    {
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
