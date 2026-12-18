using ClipChopper.WinUIApp.UiTests.Platform;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Tools;

namespace ClipChopper.WinUIApp.UiTests.Driver;

/// <summary>
/// A file picker dialog that the app shows, and the pending invoke of the button that opened it.
/// </summary>
public sealed class PickerDialog
{
    private const string AcceptButtonId = "1";
    private const string FolderNameFieldId = "1152";
    private const string CancelButtonId = "2";

    private readonly IntPtr _handle;
    private readonly Window _window;
    private readonly Task _invoke;
    private readonly AutomationElement? _saveButton;

    public PickerDialog(IntPtr handle, Window window, Task invoke, AutomationElement? saveButton)
    {
        _handle = handle;
        _window = window;
        _invoke = invoke;
        _saveButton = saveButton;
    }

    public string ReadFileType()
    {
        var result = Retry.WhileNull(
            () =>
            {
                var type = _window.FindFirstDescendant(factory => factory.ByAutomationId("FileTypeControlHost"));
                var value = type?.Patterns.Value.Pattern.Value.Value;
                return string.IsNullOrEmpty(value) ? null : value;
            },
            UiTiming.Timeout,
            UiTiming.PollInterval,
            throwOnTimeout: false,
            ignoreException: true
        );
        return result.Result ?? throw new TimeoutException("The picker did not show a file type.", result.LastException);
    }

    public void SaveAs(string path)
    {
        AcceptPath(
            path,
            () => _window.FindFirstDescendant(factory => factory.ByAutomationId("FileNameControlHost"))
                ?.FindFirstDescendant(factory => factory.ByControlType(ControlType.Edit))
        );
    }

    public void SelectFolder(string path)
    {
        AcceptPath(path, () => _window.FindFirstDescendant(factory => factory.ByAutomationId(FolderNameFieldId)));
    }

    private void AcceptPath(string path, Func<AutomationElement?> findField)
    {
        var field = Retry.WhileNull(
            findField,
            UiTiming.Timeout,
            UiTiming.PollInterval,
            throwOnTimeout: false,
            ignoreException: true
        ).Result ?? throw new TimeoutException("The picker did not show a path field.");
        var value = field.Patterns.Value.Pattern;
        value.SetValue(path);
        if (value.Value.Value != path)
        {
            throw new InvalidOperationException("The picker did not accept the requested path.");
        }

        CloseWith(AcceptButtonId);
    }

    public void Cancel()
    {
        CloseWith(CancelButtonId);
        if (_saveButton != null)
        {
            // The picker can disappear before the editor handles its result.
            Retry.WhileFalse(() => _saveButton.IsEnabled, UiTiming.Timeout, UiTiming.PollInterval, throwOnTimeout: true);
        }
    }

    private void CloseWith(string buttonId)
    {
        var button = _window.FindFirstChild(factory => factory.ByAutomationId(buttonId).And(factory.ByControlType(ControlType.Button)))
            ?? throw new InvalidOperationException($"The picker button {buttonId} was not found.");
        button.Patterns.Invoke.Pattern.Invoke();
        var closed = Retry.WhileFalse(() => !OwnedDialogFinder.IsOpen(_handle), UiTiming.Timeout, UiTiming.PollInterval, throwOnTimeout: false, ignoreException: true);
        if (!closed.Result)
        {
            throw new TimeoutException("The picker dialog did not close.", closed.LastException);
        }

        if (!_invoke.Wait(UiTiming.Timeout))
        {
            throw new TimeoutException("The button invoke did not return after the picker dialog closed.");
        }
    }
}
