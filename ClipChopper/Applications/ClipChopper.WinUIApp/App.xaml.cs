using ClipChopper.WinUIApp.CommandLine;
using ClipChopper.Configuration;
using ClipChopper.WinUIApp.Interop;
using FFMpegCore;
using FlyleafLib;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.ApplicationModel;
using Windows.ApplicationModel.Activation;
using Windows.Foundation;
using Windows.Foundation.Collections;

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
            this.InitializeComponent();
            _launchOptions = LaunchOptionsParser.Parse(Environment.GetCommandLineArgs()[1..]);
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
            var elevated = FFmpegInstallation.IsElevated();
            var paths = SettingsPaths.ForProcess(_launchOptions.UiTest, elevated);
            var settingsFile = new SettingsFile(paths.SettingsDirectory);
            var settings = settingsFile.Load(elevated);
            var installation = settings.FFmpegSettings is { } ffmpeg
                ? FFmpegInstallation.ForProcess(ffmpeg, elevated, paths.FFmpegTestRoot, selectedFolder)
                : null;
            if (installation == null || installation.Find() is not { } folder)
            {
                ShowSetup(installation);
                return;
            }

            try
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
            catch (Exception)
            {
                // Flyleaf wraps native load failures in Exception and cannot start twice.
                ShowSetup(installation, folder);
                return;
            }

            // A build can pass the file checks but fail to load a native dependency.
            if (selectedFolder != null && selectedFolder == folder && !elevated)
            {
                settingsFile.TrySaveFFmpegFolder(folder);
            }

            GlobalFFOptions.Configure(new FFOptions { BinaryFolder = folder });
            var window = new MainWindow(_launchOptions, settingsFile, settings.UserSettings);
            var setup = m_window;
            Show(window);
            setup?.Close();

            if (_launchOptions.OpenFile is { } path && File.Exists(path))
            {
                window.OpenFile(path);
            }
        }

        private void ShowSetup(FFmpegInstallation? installation, string? failedFolder = null)
        {
            if (m_window is FFmpegSetupWindow setup)
            {
                setup.UpdateInstructions(installation, failedFolder, retryAttempt: true);
                return;
            }

            setup = new FFmpegSetupWindow(StartPlayer);
            setup.UpdateInstructions(installation, failedFolder, retryAttempt: false);
            Show(setup);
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

        private Window? m_window;
    }
}
