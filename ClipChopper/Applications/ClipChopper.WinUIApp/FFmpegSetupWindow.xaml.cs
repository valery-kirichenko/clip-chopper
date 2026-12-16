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
                Failure.Text = $"Cannot read the FFmpeg settings. Check {FFmpegSettings.FileName} next to ClipChopper.exe and select Retry.";
                Failure.Visibility = Visibility.Visible;
                return;
            }

            Download.NavigateUri = settings.DownloadUrl;
            InstallPath.Text = folder;
            TestedVersion.Text = $"Tested with FFmpeg {settings.TestedVersion}. Older or newer builds can be incompatible.";
            Instructions.Visibility = Visibility.Visible;
            Failure.Text = canRetry
                ? "No compatible build found. Check the folder or try the tested version."
                : "Clip Chopper could not load FFmpeg. Replace the files and restart Clip Chopper.";
            Failure.Visibility = retryAttempt || !canRetry ? Visibility.Visible : Visibility.Collapsed;
        }

        private void OnLoaded(object sender, RoutedEventArgs args)
        {
            var scale = ((FrameworkElement)sender).XamlRoot.RasterizationScale;
            AppWindow.ResizeClient(new SizeInt32((int)(540 * scale), (int)(500 * scale)));
        }

        private void OnClose(object sender, RoutedEventArgs args) => Close();
    }
}
