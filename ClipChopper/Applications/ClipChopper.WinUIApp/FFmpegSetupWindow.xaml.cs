using Microsoft.UI.Xaml;
using System;
using Windows.Graphics;

namespace ClipChopper.WinUIApp
{
    internal sealed partial class FFmpegSetupWindow : Window
    {
        public FFmpegSetupWindow(FFmpegInstallation installation, Action retry)
        {
            InitializeComponent();
            ExtendsContentIntoTitleBar = true;
            SetTitleBar(Header);
            InstallPath.Text = installation.UserFolder != null
                ? FFmpegInstallation.UserBin("%LOCALAPPDATA%")
                : @"%ProgramFiles%\FFmpeg\bin";
            Retry.Click += (_, _) => retry();
        }

        public void ShowFailure(bool canRetry)
        {
            Retry.IsEnabled = canRetry;
            Failure.Text = canRetry
                ? "No compatible build found. Check the folder and use the shared x64 build."
                : "Clip Chopper could not load FFmpeg. Replace the files and restart Clip Chopper.";
            Failure.Visibility = Visibility.Visible;
        }

        private void OnLoaded(object sender, RoutedEventArgs args)
        {
            var scale = ((FrameworkElement)sender).XamlRoot.RasterizationScale;
            AppWindow.ResizeClient(new SizeInt32((int)(540 * scale), (int)(445 * scale)));
        }

        private void OnClose(object sender, RoutedEventArgs args) => Close();
    }
}
