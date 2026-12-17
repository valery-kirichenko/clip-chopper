using ClipChopper.WinUIApp.CommandLine;
using ClipChopper.Configuration;
using ClipChopper.FFmpegSetup;
using ClipChopper.WinUIApp.Interop;
using FFMpegCore;
using FlyleafLib;
using Microsoft.UI.Xaml;
using System;
using System.IO;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace ClipChopper.WinUIApp
{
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
            if (_launchOptions.Theme is { } theme)
            {
                RequestedTheme = ToApplicationTheme(theme);
            }
        }

        /// <summary>
        /// Invoked when the application is launched.
        /// </summary>
        /// <param name="args">Details about the launch request and process.</param>
        protected override void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
        {
            StartPlayer();
        }

        private void StartPlayer(string? selectedFolder = null)
        {
            var setup = m_window as FFmpegSetupWindow;
            var result = FFmpegStartup.Start(_paths, _elevated, StartEngine, retry: setup != null, selectedFolder: selectedFolder);
            if (result is FFmpegStartup.Setup request)
            {
                var dialog = setup ?? new FFmpegSetupWindow(StartPlayer);
                dialog.UpdateInstructions(request);
                if (setup == null)
                {
                    Show(dialog);
                }

                return;
            }

            var ready = (FFmpegStartup.Ready)result;
            GlobalFFOptions.Configure(new FFOptions { BinaryFolder = ready.Folder });
            var window = new MainWindow(_launchOptions, ready.File, ready.Settings, ready.Folder);
            Show(window);
            setup?.Close();

            if (_launchOptions.OpenFile is { } path && File.Exists(path))
            {
                window.OpenFile(path);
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
            if (_launchOptions.UiTest)
            {
                NoActivateWindow.Show(window);
            }
            else
            {
                window.Activate();
            }
        }

        private static ApplicationTheme ToApplicationTheme(LaunchTheme theme)
        {
            return theme switch
            {
                LaunchTheme.Light => ApplicationTheme.Light,
                LaunchTheme.Dark => ApplicationTheme.Dark,
                _ => throw new ArgumentOutOfRangeException(nameof(theme), theme, null),
            };
        }

        private readonly LaunchOptions _launchOptions;
        private readonly bool _elevated;
        private readonly SettingsPaths _paths;

        private Window? m_window;
    }
}
