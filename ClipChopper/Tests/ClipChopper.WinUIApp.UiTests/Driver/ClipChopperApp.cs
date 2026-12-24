using System.Diagnostics;
using System.Drawing;
using ClipChopper.WinUIApp.CommandLine;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using ClipChopper.WinUIApp.UiTests.Platform;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Conditions;
using FlaUI.Core.Tools;
using FlaUI.UIA3;

namespace ClipChopper.WinUIApp.UiTests.Driver;

/// <summary>
/// The only code that starts the app, attaches UI Automation, and sets the window position and size.
/// It makes the test host per-monitor DPI aware first, so all positions and sizes are physical pixels.
/// By default, it starts the app on a hidden desktop. See UiTestMode for the visible mode.
/// </summary>
public sealed class ClipChopperApp : IDisposable
{
    private readonly Process _process;
    private readonly UIA3Automation _automation;
    private readonly KillOnCloseJob _job;
    private readonly HiddenDesktop? _desktop;
    private readonly IntPtr _windowHandle;
    private readonly string? _settingsDirectory;
    private bool _disposed;

    private ClipChopperApp(Process process, UIA3Automation automation, KillOnCloseJob job, HiddenDesktop? desktop, IntPtr windowHandle, Window window, string? settingsDirectory)
    {
        _process = process;
        _automation = automation;
        _job = job;
        _desktop = desktop;
        _windowHandle = windowHandle;
        _settingsDirectory = settingsDirectory;
        Window = window;
        Page = new MainWindowPage(window, automation);
    }

    public Window Window { get; }

    public MainWindowPage Page { get; }

    public uint WindowDpi => WindowDpiReader.Read(_windowHandle);

    public bool HasExited => _process.HasExited;

    public bool IsElevated => ProcessElevation.IsElevated(_process);

    public bool HasNoActivateStyle => WindowStyleReader.HasNoActivateStyle(_windowHandle);

    public bool IsMaximized => DesktopWindows.IsMaximized(_windowHandle);
    public bool IsMinimized => WindowStyleReader.IsMinimized(_windowHandle);
    public void Maximize() => DesktopWindows.Maximize(_windowHandle);
    public void Restore() => DesktopWindows.Restore(_windowHandle);
    public void Minimize() => DesktopWindows.Minimize(_windowHandle);

    public int ProcessId => _process.Id;

    public string? DesktopName => _desktop?.Name;

    public void NotifyActivation(bool active)
    {
        if (_desktop == null)
        {
            throw new InvalidOperationException("Activation tests require a hidden desktop.");
        }

        DesktopWindows.NotifyActivation(_windowHandle, active);
    }

    public AutomationElement WaitForMoreItem(string id)
    {
        var item = Retry.WhileNull(
            () => FindMoreItem(id),
            UiTiming.Timeout,
            UiTiming.PollInterval,
            throwOnTimeout: false,
            ignoreException: true
        );
        return item.Result ?? throw new TimeoutException($"More did not show {id}.", item.LastException);
    }

    public AutomationElement? FindMoreItem(string id)
    {
        var condition = _automation.ConditionFactory.ByAutomationId(id);
        return Window.FindFirstDescendant(condition) ?? FindPopupItem(condition);
    }

    public static ClipChopperApp Launch(AppLaunchOptions options)
    {
        DpiAwareness.EnablePerMonitorV2();
        HiddenDesktop? desktop = null;
        Process? process = null;
        KillOnCloseJob? job = null;
        UIA3Automation? automation = null;
        try
        {
            desktop = UiTestMode.IsVisible ? null : HiddenDesktop.Create();
            var started = AppProcessStarter.Start(TestPaths.AppExePath, BuildArguments(options), desktop?.StartupName, UiTiming.Timeout);
            process = started.Process;
            job = started.Job;
            RunSafety.Record($"Started editor PID {process.Id}.");
            automation = new UIA3Automation();
            var windowHandle = MainWindowFinder.WaitForHandle(process, desktop?.Handle, options.StartTimeout, UiTiming.PollInterval, previous: IntPtr.Zero);
            var window = automation.FromHandle(windowHandle).AsWindow();
            if (options.WindowPosition is { } position)
            {
                window.Patterns.Transform.Pattern.Move(position.X, position.Y);
            }
            if (ResolveWindowSize(options, windowHandle) is { } windowSize)
            {
                window.Patterns.Transform.Pattern.Resize(windowSize.Width, windowSize.Height);
                WaitForSize(window, windowSize);
            }
            return new ClipChopperApp(process, automation, job, desktop, windowHandle, window, options.IsolatedSettingsDirectory);
        }
        catch
        {
            Cleanup(process, automation, job, desktop, options.IsolatedSettingsDirectory);
            throw;
        }
    }

    public MainWindowPage WaitForEditorAfterSetup()
    {
        var editor = MainWindowFinder.WaitForHandle(_process, _desktop?.Handle, UiTiming.Timeout, UiTiming.PollInterval, _windowHandle);
        return new MainWindowPage(_automation.FromHandle(editor).AsWindow(), _automation);
    }

    /// <summary>
    /// Invokes a picker button and waits until the app shows the file dialog, owned by the main window.
    /// </summary>
    public PickerDialog OpenPicker(PickerButton picker)
    {
        AutomationElement button;
        if (picker == PickerButton.SaveClip)
        {
            button = OpenSaveAsCommand();
        }
        else
        {
            button = Page.FindPickerButton(picker);
        }

        return OpenPicker(button, _windowHandle, picker.ToString(), picker == PickerButton.SaveClip ? Page.SaveButton : null);
    }

    private AutomationElement OpenSaveAsCommand()
    {
        Page.SaveMenuButton.Patterns.Invoke.Pattern.Invoke();
        return FindMenuItem(_automation.ConditionFactory.ByAutomationId("SaveAsMenuItem"));
    }

    public PickerDialog OpenOutputFolderPicker(AdvancedSavePage page)
    {
        return OpenPicker(page.ChooseFolderButton, page.Handle, "output folder", saveButton: null);
    }

    public void InvokeSaveAs() => OpenSaveAsCommand().Patterns.Invoke.Pattern.Invoke();

    public void ChooseSuggestion(string name) =>
        FindMenuItem(_automation.ConditionFactory.ByName(name)).Patterns.Invoke.Pattern.Invoke();

    private PickerDialog OpenPicker(AutomationElement button, IntPtr owner, string picker, AutomationElement? saveButton)
    {
        var invoke = Task.Run(() => button.Patterns.Invoke.Pattern.Invoke());
        var desktop = _desktop?.Handle;
        var found = Retry.WhileNull(
            () => OwnedDialogFinder.FindVisible(desktop, owner) ?? (_process.HasExited ? IntPtr.Zero : null),
            UiTiming.Timeout,
            UiTiming.PollInterval,
            throwOnTimeout: false,
            ignoreException: true
        );
        if (found.Result is not { } handle || handle == IntPtr.Zero)
        {
            var appState = _process.HasExited ? $"The app exited with code 0x{_process.ExitCode:X8}." : "The app still runs.";
            throw new TimeoutException($"The {picker} picker did not open. {appState}", invoke.Exception);
        }

        return new PickerDialog(handle, _automation.FromHandle(handle).AsWindow(), invoke, saveButton);
    }

    public void SelectSortOption(string name)
    {
        Page.SortButton.Patterns.Invoke.Pattern.Invoke();
        var item = FindMenuItem(_automation.ConditionFactory.ByName(name));
        item.Patterns.Toggle.Pattern.Toggle();
    }

    private AutomationElement FindMenuItem(ConditionBase condition)
    {
        var item = Retry.WhileNull(
            () => FindPopupItem(condition),
            UiTiming.Timeout,
            UiTiming.PollInterval,
            throwOnTimeout: false,
            ignoreException: true
        );
        return item.Result ?? throw new TimeoutException("The menu item did not appear.", item.LastException);
    }

    private AutomationElement? FindPopupItem(ConditionBase condition)
    {
        return DesktopWindows.FindVisible(_desktop?.Handle, ProcessId)
            .Where(handle => DesktopWindows.ReadClassName(handle) == "Microsoft.UI.Content.PopupWindowSiteBridge")
            .Select(handle => _automation.FromHandle(handle).FindFirstDescendant(condition))
            .FirstOrDefault(element => element != null);
    }

    public AdvancedSavePage OpenAdvancedSave()
    {
        Page.SaveMenuButton.Patterns.Invoke.Pattern.Invoke();
        var menuItem = FindMenuItem(_automation.ConditionFactory.ByAutomationId("AdvancedSaveMenuItem"));
        menuItem.Patterns.Invoke.Pattern.Invoke();
        return WaitForAdvancedSave();
    }

    internal AdvancedSavePage OpenAdvancedSave(SettingsPage settings)
    {
        settings.Invoke("OpenAdvancedSave");
        return WaitForAdvancedSave();
    }

    private AdvancedSavePage WaitForAdvancedSave()
    {
        return new AdvancedSavePage(FindSecondaryWindow("Advanced Save"));
    }

    internal SettingsPage OpenSettings()
    {
        RunSafety.Record($"Editor PID {ProcessId}: looking for More.");
        Page.MoreButton.Patterns.Invoke.Pattern.Invoke();
        RunSafety.Record($"Editor PID {ProcessId}: More invoked. Looking for Settings.");
        var settings = WaitForMoreItem("SettingsButton");
        RunSafety.Record($"Editor PID {ProcessId}: invoking Settings.");
        settings.Patterns.Invoke.Pattern.Invoke();
        var page = new SettingsPage(FindSecondaryWindow("Settings"));
        RunSafety.Record($"Editor PID {ProcessId}: Settings visible.");
        return page;
    }

    internal SettingsPage OpenUpdateNotice()
    {
        var notice = Window.FindFirstDescendant(factory => factory.ByAutomationId("UpdateNotice"));
        if (notice == null || notice.IsOffscreen)
        {
            throw new InvalidOperationException("The update notice is missing.");
        }
        notice.Patterns.Invoke.Pattern.Invoke();
        return new SettingsPage(FindSecondaryWindow("Settings"));
    }

    private Window FindSecondaryWindow(string title)
    {
        var found = Retry.WhileNull(
            () => DesktopWindows.FindVisible(_desktop?.Handle, ProcessId)
                .Where(handle => handle != _windowHandle && DesktopWindows.ReadClassName(handle) == MainWindowFinder.MainWindowClassName)
                .Select(handle => _automation.FromHandle(handle).AsWindow())
                .SingleOrDefault(window => window.Title == title),
            UiTiming.Timeout,
            UiTiming.PollInterval,
            throwOnTimeout: false,
            ignoreException: true
        );
        return found.Result ?? throw new TimeoutException($"The {title} window did not open.", found.LastException);
    }

    public bool CloseMainWindow() =>
        RequestMainWindowClose() && _process.WaitForExit(UiTiming.Timeout) && _process.ExitCode == 0;

    public bool RequestMainWindowClose()
    {
        if (IsMinimized)
        {
            return DesktopWindows.Close(_windowHandle);
        }

        InvokeCloseButton(Window);
        return true;
    }

    internal static void InvokeCloseButton(Window window)
    {
        var close = window.FindFirstDescendant(factory => factory.ByAutomationId("Close"))
            ?? throw new InvalidOperationException("The window has no Close button.");
        close.Patterns.Invoke.Pattern.Invoke();
    }

    public Bitmap Capture(string name)
    {
        var bitmap = WindowCapture.Print(_windowHandle, Window.BoundingRectangle.Size);
        try
        {
            Save(bitmap, name);
            return bitmap;
        }
        catch
        {
            bitmap.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Saves a named region of a capture of the window to the artifacts folder.
    /// The region is in physical pixels, the same pixels as the capture.
    /// </summary>
    public static void SaveRegion(Bitmap capture, string name, Rectangle region)
    {
        using var crop = capture.Clone(region, capture.PixelFormat);
        Save(crop, name);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Cleanup(_process, _automation, _job, _desktop, _settingsDirectory);
    }

    internal static void Save(Bitmap bitmap, string name)
    {
        var path = Path.Combine(TestPaths.ArtifactsDir, name + ".png");
        Directory.CreateDirectory(TestPaths.ArtifactsDir);
        bitmap.Save(path, System.Drawing.Imaging.ImageFormat.Png);
    }

    private static IReadOnlyList<string> BuildArguments(AppLaunchOptions options)
    {
        var launchOptions = new LaunchOptions
        {
            Theme = options.Theme,
            OpenFile = options.OpenFile,
            ExposeRange = options.ExposeRange,
            UiTest = true,
        };
        return LaunchArguments.From(launchOptions);
    }

    private static Size? ResolveWindowSize(AppLaunchOptions options, IntPtr windowHandle)
    {
        if (options.LogicalWindowSize is not { } logicalSize)
        {
            return options.WindowSize;
        }

        var dpi = WindowDpiReader.Read(windowHandle);
        return new Size(CaptureRegions.Scale(logicalSize.Width, dpi), CaptureRegions.Scale(logicalSize.Height, dpi));
    }

    private static void WaitForSize(Window window, Size size)
    {
        var actual = Size.Empty;
        var resized = Retry.WhileFalse(
            () =>
            {
                actual = window.BoundingRectangle.Size;
                return actual == size;
            },
            UiTiming.Timeout,
            UiTiming.PollInterval,
            throwOnTimeout: false,
            ignoreException: true
        );
        if (!resized.Result)
        {
            throw new TimeoutException($"The app window is {actual.Width} x {actual.Height}, expected {size.Width} x {size.Height} physical pixels.", resized.LastException);
        }
    }

    private static void Cleanup(Process? process, UIA3Automation? automation, KillOnCloseJob? job, HiddenDesktop? desktop, string? settingsDirectory)
    {
        using (desktop)
        using (process)
        using (job)
        using (automation)
        {
            if (process != null && job != null)
            {
                try
                {
                    if (!process.HasExited)
                    {
                        RequestClose(process.Id, desktop);
                    }
                    job.WaitForShutdown(process, settingsDirectory, UiTiming.Timeout, UiTiming.PollInterval);
                    RunSafety.Record($"Editor PID {process.Id} exited with code {process.ExitCode}. Its job is empty.");
                }
                catch (Exception error)
                {
                    // Report through the xUnit after-hook so cleanup cannot hide a launch or assertion failure.
                    var reason = $"Cleanup failed for editor PID {process.Id}. {error.Message}";
                    RunSafety.Record(reason);
                    RunSafety.Stop(reason);
                }
            }
        }
    }

    private static void RequestClose(int processId, HiddenDesktop? desktop)
    {
        // The editor can replace the setup window. Enumerate the current windows on its desktop.
        foreach (var window in DesktopWindows.FindVisible(desktop?.Handle, processId))
        {
            if (DesktopWindows.ReadClassName(window) == MainWindowFinder.MainWindowClassName)
            {
                if (OwnedDialogFinder.FindVisible(desktop?.Handle, window) is { } dialog)
                {
                    DesktopWindows.Close(dialog);
                }
                DesktopWindows.Close(window);
            }
        }
    }
}
