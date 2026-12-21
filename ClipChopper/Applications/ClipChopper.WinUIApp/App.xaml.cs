using ClipChopper.WinUIApp.CommandLine;
using ClipChopper.Configuration;
using ClipChopper.FFmpegSetup;
using ClipChopper.Logging;
using ClipChopper.WinUIApp.Interop;
using FFMpegCore;
using FlyleafLib;
using Microsoft.UI.Xaml;
using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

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
        _launchOptions = LaunchOptionsParser.Parse(Environment.GetCommandLineArgs()[1..]);
        _elevated = FFmpegStartup.IsElevated();
        _paths = SettingsPaths.ForProcess(_launchOptions.UiTest, _elevated);
        Operations = new OperationLog(_paths.SettingsDirectory);
        Operations.Started(Operation.Startup);
        if (_paths.SettingsDirectory is { } directory)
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
        ShowStartupResult(FFmpegStartup.Start(_paths, _elevated, StartEngine, Operations));
    }

    private void RetryStartup(string? selectedFolder) =>
        ShowStartupResult(FFmpegStartup.Retry(_paths, _elevated, StartEngine, selectedFolder, Operations));

    private void ShowStartupResult(FFmpegStartup result)
    {
        var setup = m_window as FFmpegSetupWindow;
        if (result is FFmpegStartup.Setup request)
        {
            var dialog = setup ?? new FFmpegSetupWindow(RetryStartup);
            WindowAppearance.Apply(dialog, request.Appearance, _launchOptions.Theme);
            dialog.UpdateInstructions(request);
            if (setup == null)
            {
                Show(dialog);
            }

            return;
        }

        var ready = (FFmpegStartup.Ready)result;
        GlobalFFOptions.Configure(new FFOptions { BinaryFolder = ready.Folder });
        HttpMessageHandler transport = _launchOptions.UiTest
            ? new OfflineReleases(_paths.SettingsDirectory)
            : new HttpClientHandler { AllowAutoRedirect = false };
        var updates = new UpdateSession(ready.File, ready.Settings.UserSettings.Updates, _paths.SettingsDirectory, transport);
        var window = new MainWindow(_launchOptions, ready.File, ready.Settings, ready.Folder, updates);
        Show(window);
        if (!_launchOptions.UiTest)
        {
            window.DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, updates.Start);
        }
        setup?.Close();
        Operations.Succeeded(Operation.Startup);

        if (_launchOptions.OpenFile is { } path)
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

    // The isolated UI test process must never contact GitHub, even for a manual check.
    private sealed class OfflineReleases(string? directory) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (directory == null)
            {
                throw new HttpRequestException();
            }

            var file = Path.Combine(directory, "test-release.json");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StreamContent(File.OpenRead(file)),
            });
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
        if (_launchOptions.UiTest)
        {
            NoActivateWindow.Show(window);
        }
        else
        {
            window.Activate();
        }
    }

    // The App constructor sets this before it creates any window.
    internal static OperationLog Operations { get; private set; } = null!;

    private readonly LaunchOptions _launchOptions;
    private readonly bool _elevated;
    private readonly SettingsPaths _paths;

    private Window? m_window;
}
