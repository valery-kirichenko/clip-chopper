using System.Diagnostics;
using System.Drawing;
using ClipChopper.WinUIApp.CommandLine;
using ClipChopper.WinUIApp.UiTests.Platform;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Tools;
using FlaUI.UIA3;

namespace ClipChopper.WinUIApp.UiTests.Driver;

/// <summary>
/// The only code that starts the app, attaches UI Automation, and sets the window position and size.
/// It makes the test host per-monitor DPI aware first, so all positions and sizes are physical pixels.
/// A hidden (windowless) mode can be added here later.
/// </summary>
public sealed class ClipChopperApp : IDisposable
{
    private readonly Process _process;
    private readonly UIA3Automation _automation;
    private readonly KillOnCloseJob _job;
    private readonly IntPtr _windowHandle;

    private ClipChopperApp(Process process, UIA3Automation automation, KillOnCloseJob job, IntPtr windowHandle, Window window)
    {
        _process = process;
        _automation = automation;
        _job = job;
        _windowHandle = windowHandle;
        Window = window;
        Page = new MainWindowPage(window, automation);
    }

    public Window Window { get; }

    public MainWindowPage Page { get; }

    public uint WindowDpi => WindowDpiReader.Read(_windowHandle);

    public bool HasExited => _process.HasExited;

    public bool IsElevated => ProcessElevation.IsElevated(_process);

    public static ClipChopperApp Launch(AppLaunchOptions options)
    {
        DpiAwareness.EnablePerMonitorV2();
        var process = Process.Start(CreateStartInfo(options))!;
        KillOnCloseJob? job = null;
        UIA3Automation? automation = null;
        try
        {
            job = KillOnCloseJob.Assign(process);
            automation = new UIA3Automation();
            var windowHandle = MainWindowFinder.WaitForHandle(process, options.StartTimeout, UiTiming.PollInterval);
            var window = automation.FromHandle(windowHandle).AsWindow();
            var transform = window.Patterns.Transform.Pattern;
            transform.Move(options.WindowPosition.X, options.WindowPosition.Y);
            var windowSize = ResolveWindowSize(options, windowHandle);
            transform.Resize(windowSize.Width, windowSize.Height);
            WaitForSize(window, windowSize);
            return new ClipChopperApp(process, automation, job, windowHandle, window);
        }
        catch
        {
            Cleanup(process, automation, job);
            throw;
        }
    }

    /// <summary>
    /// Invokes a picker button and waits until the app shows the file dialog, owned by the main window.
    /// </summary>
    public PickerDialog OpenPicker(PickerButton picker)
    {
        var button = Page.FindPickerButton(picker);
        var invoke = Task.Run(() => button.Patterns.Invoke.Pattern.Invoke());
        var found = Retry.WhileNull(() => OwnedDialogFinder.FindVisible(_windowHandle) ?? (_process.HasExited ? IntPtr.Zero : null), UiTiming.Timeout, UiTiming.PollInterval, throwOnTimeout: false, ignoreException: true);
        if (found.Result is not { } handle || handle == IntPtr.Zero)
        {
            var appState = _process.HasExited ? $"The app exited with code 0x{_process.ExitCode:X8}." : "The app still runs.";
            throw new TimeoutException($"The {picker} picker did not open. {appState}", invoke.Exception);
        }

        return new PickerDialog(handle, _automation.FromHandle(handle).AsWindow(), invoke);
    }

    public Bitmap Capture(string name)
    {
        var bitmap = WindowCapture.Print(_windowHandle, Window.BoundingRectangle.Size);
        Save(bitmap, name);
        return bitmap;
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
        Cleanup(_process, _automation, _job);
    }

    private static void Save(Bitmap bitmap, string name)
    {
        var path = Path.Combine(TestPaths.ArtifactsDir, name + ".png");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        bitmap.Save(path, System.Drawing.Imaging.ImageFormat.Png);
    }

    private static ProcessStartInfo CreateStartInfo(AppLaunchOptions options)
    {
        var startInfo = new ProcessStartInfo(TestPaths.AppExePath)
        {
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(TestPaths.AppExePath)!,
        };
        var launchOptions = new LaunchOptions
        {
            Theme = options.Theme,
            OpenFile = options.OpenFile,
            ExposeRange = options.ExposeRange,
        };
        foreach (var argument in LaunchArguments.From(launchOptions))
        {
            startInfo.ArgumentList.Add(argument);
        }

        return startInfo;
    }

    private static Size ResolveWindowSize(AppLaunchOptions options, IntPtr windowHandle)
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

    private static void Cleanup(Process process, UIA3Automation? automation, KillOnCloseJob? job)
    {
        if (!process.HasExited)
        {
            process.Kill(entireProcessTree: true);
            process.WaitForExit(TimeSpan.FromSeconds(10));
        }

        automation?.Dispose();
        job?.Dispose();
        process.Dispose();
    }
}
