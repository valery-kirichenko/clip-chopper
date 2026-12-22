using ClipChopper.WinUIApp.CommandLine;
using ClipChopper.WinUIApp.Editor;
using ClipChopper.WinUIApp.Startup;
using ClipChopper.WinUIApp.Windowing;
using ClipChopper.Configuration;
using ClipChopper.FFmpegSetup;
using ClipChopper.Logging;
using FFMpegCore;
using FlyleafLib;
using Microsoft.UI.Xaml;
using System;
using System.IO;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace ClipChopper.WinUIApp;

/// <summary>
/// Provides application-specific behavior to supplement the default Application class.
/// </summary>
public partial class App : Application
{
    /// <summary>
    /// Initializes the singleton application object.  This is the first line of authored code
    /// executed, and as such is the logical equivalent of main() or WinMain().
    /// </summary>
    public App()
    {
        var options = LaunchOptionsParser.Parse(Environment.GetCommandLineArgs()[1..]);
        _startup = new StartupSession(options, FFmpegStartup.IsElevated());
        Operations = new OperationLog(_startup.Paths.SettingsDirectory);
        Operations.Started(Operation.Startup);
        if (_startup.Paths.SettingsDirectory is { } directory)
        {
            var log = new CrashLog(directory);
            var queue = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
            System.Threading.SynchronizationContext.SetSynchronizationContext(new CrashLoggingContext(queue, log));
            UnhandledException += (_, args) => log.Write(args.Exception);
            AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            {
                if (args.ExceptionObject is Exception error)
                {
                    log.Write(error);
                }
            };
        }

        InitializeComponent();
    }

    /// <summary>
    /// Invoked when the application is launched.
    /// </summary>
    /// <param name="args">Details about the launch request and process.</param>
    protected override void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
    {
        ShowStartupResult(FFmpegStartup.Start(_startup.Paths, _startup.Elevated, StartEngine, Operations));
    }

    private void RetryStartup(string? selectedFolder) =>
        ShowStartupResult(FFmpegStartup.Retry(_startup.Paths, _startup.Elevated, StartEngine, selectedFolder, Operations));

    private void ShowStartupResult(FFmpegStartup result)
    {
        var setup = m_window as FFmpegSetupWindow;
        if (result is FFmpegSetupRequired request)
        {
            var dialog = setup ?? new FFmpegSetupWindow(RetryStartup);
            WindowAppearance.Apply(dialog, request.Appearance, _startup.Theme);
            dialog.UpdateInstructions(request);
            if (setup == null)
            {
                Show(dialog);
            }

            return;
        }

        var ready = (FFmpegReady)result;
        GlobalFFOptions.Configure(new FFOptions { BinaryFolder = ready.Folder });
        var updates = _startup.CreateUpdates(ready.File, ready.Settings.UserSettings.Updates);
        var window = new MainWindow(_startup, ready.File, ready.Settings, ready.Folder, updates);
        Show(window);
        _startup.ScheduleUpdates(window, updates);
        setup?.Close();
        Operations.Succeeded(Operation.Startup);

        if (_startup.OpenFile is { } path)
        {
            if (File.Exists(path))
            {
                window.OpenFile(path);
            }
            else
            {
                Operations.Failed(Operation.FileOpen, FailureReason.MissingFile);
            }
        }
    }

    private static void StartEngine(string folder)
    {
        Engine.Start(new EngineConfig
        {
#if DEBUG
            LogOutput = @"C:\Flyleaf\log.txt",
            LogLevel = LogLevel.Debug,
            FFmpegLogLevel = Flyleaf.FFmpeg.LogLevel.Debug,
#endif
            UIRefresh = true,
            UIRefreshInterval = AppConstants.UIRefreshInterval,
            FFmpegPath = folder,
            FFmpegLoadProfile = Flyleaf.FFmpeg.LoadProfile.Filters,
        });
    }

    private void Show(Window window)
    {
        m_window = window;
        window.Closed += (_, _) =>
        {
            if (window != m_window)
            {
                return;
            }

            if (window is FFmpegSetupWindow)
            {
                Operations.Cancelled(Operation.Startup);
            }
            Operations.Succeeded(Operation.Exit);
            Operations.Dispose();
        };
        _startup.ShowWindow(window);
    }

    // The App constructor sets this before it creates any window.
    internal static OperationLog Operations { get; private set; } = null!;

    private readonly StartupSession _startup;

    private Window? m_window;
}
