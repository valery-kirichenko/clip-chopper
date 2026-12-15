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

    public bool HasSaveButton => Window.FindFirstDescendant(factory => factory.ByName("Save").And(factory.ByControlType(ControlType.Button))) != null;

    public void SelectTab(string name)
    {
        Find(name, ControlType.TabItem).Patterns.SelectionItem.Pattern.Select();
    }

    public bool ShowsOnlyHeading(string expected, string previous)
    {
        var heading = Find(expected, ControlType.Text);
        return !heading.IsOffscreen && Window.FindFirstDescendant(factory => factory.ByName(previous)) == null;
    }

    public void ChooseFileType(string name)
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
