using Microsoft.UI.Xaml;
using System;
using Windows.Graphics;
using ClipChopper.Configuration;

namespace ClipChopper.WinUIApp
{
    internal sealed partial class FFmpegSetupWindow : Window
    {
        public FFmpegSetupWindow(Action retry)
        {
            InitializeComponent();
            Title = AppConstants.DisplayName;
            Header.Title = Title;
            Requirement.Text = $"{Title} needs FFmpeg to play and save videos.";
            DownloadHeading.Text = $"1. Download the Windows {AppConstants.Architecture} shared build";
            CopyInstructions.Text = $"Extract the shared ZIP. Copy {AppConstants.FFmpegExecutable}, {AppConstants.FFprobeExecutable} and all DLLs from bin into this folder. Then select Retry.";
            ExtendsContentIntoTitleBar = true;
            SetTitleBar(Header);
            Retry.Click += (_, _) => retry();
        }

        public void UpdateInstructions(FFmpegSettings? settings, string? folder, bool canRetry, bool retryAttempt)
        {
            Retry.IsEnabled = canRetry;
            if (settings == null || folder == null)
            {
                Instructions.Visibility = Visibility.Collapsed;
                Failure.Text = $"Cannot read the settings. Check {SettingsPaths.DefaultFileHint} and select Retry.";
                Failure.Visibility = Visibility.Visible;
                return;
            }

            Download.NavigateUri = settings.DownloadUrl;
            InstallPath.Text = folder;
            TestedVersion.Text = $"Tested with FFmpeg {settings.TestedVersion}. Older or newer builds can be incompatible.";
            Instructions.Visibility = Visibility.Visible;
            Failure.Text = canRetry
                ? "No compatible build found. Check the folder or try the tested version."
                : $"{Title} could not load FFmpeg. Replace the files and restart {Title}.";
            Failure.Visibility = retryAttempt || !canRetry ? Visibility.Visible : Visibility.Collapsed;
        }

        private void OnLoaded(object sender, RoutedEventArgs args)
        {
            var scale = ((FrameworkElement)sender).XamlRoot.RasterizationScale;
            AppWindow.ResizeClient(new SizeInt32((int)(AppConstants.FFmpegSetupWidth * scale), (int)(AppConstants.FFmpegSetupHeight * scale)));
        }

        private void OnClose(object sender, RoutedEventArgs args) => Close();
    }
}
