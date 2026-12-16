using ClipChopper.Configuration;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.Windows.Storage.Pickers;
using System;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using Windows.Graphics;

namespace ClipChopper.WinUIApp
{
    internal sealed partial class FFmpegSetupWindow : Window
    {
        private static readonly HttpClient Client = CreateClient();
        private readonly Action<string?> _retry;
        private FFmpegInstallation? _installation;
        private FFmpegDownloader? _download;
        private bool _closeRequested;

        public FFmpegSetupWindow(Action<string?> retry)
        {
            _retry = retry;
            InitializeComponent();
            AutomationProperties.SetAutomationId(Failure, FFmpegSetupIds.Failure);
            AutomationProperties.SetAutomationId(SourceLabel, FFmpegSetupIds.Source);
            AutomationProperties.SetAutomationId(TestedVersion, FFmpegSetupIds.TestedVersion);
            AutomationProperties.SetAutomationId(Install, FFmpegSetupIds.Install);
            AutomationProperties.SetAutomationId(Choose, FFmpegSetupIds.Choose);
            AutomationProperties.SetAutomationId(Status, FFmpegSetupIds.Status);
            AutomationProperties.SetAutomationId(InstallPath, FFmpegSetupIds.Path);
            AutomationProperties.SetAutomationId(CopyInstructions, FFmpegSetupIds.CopyInstructions);
            AutomationProperties.SetAutomationId(Retry, FFmpegSetupIds.Retry);
            AutomationProperties.SetAutomationId(Cancel, FFmpegSetupIds.Cancel);
            Title = AppConstants.DisplayName;
            Header.Title = Title;
            Requirement.Text = $"{Title} needs FFmpeg to play and save videos.";
            ExtendsContentIntoTitleBar = true;
            SetTitleBar(Header);
            Retry.Click += (_, _) => _retry(null);
            AppWindow.Closing += (_, args) =>
            {
                if (_download != null)
                {
                    args.Cancel = true;
                    RequestClose();
                }
            };
        }

        private static HttpClient CreateClient()
        {
            var client = new HttpClient { Timeout = AppConstants.FFmpegDownloadIdleTimeout };
            client.DefaultRequestHeaders.UserAgent.ParseAdd(AppConstants.ProductName);
            return client;
        }

        public void UpdateInstructions(FFmpegInstallation? installation, string? failedFolder, bool retryAttempt)
        {
            _installation = installation;
            Retry.IsEnabled = failedFolder == null;
            Status.Visibility = Visibility.Collapsed;
            Failure.Visibility = Visibility.Collapsed;
            if (installation == null || (failedFolder ?? installation.InstallFolder) is not { } folder)
            {
                Instructions.Visibility = Visibility.Collapsed;
                ShowError($"Cannot read the settings. Check {SettingsPaths.DefaultFileHint} and select Retry.");
                return;
            }

            var settings = installation.Settings;
            var version = settings.DownloadVersion?.ToString() ?? "latest stable";
            Download.NavigateUri = settings.DownloadUrl;
            InstallPath.Text = folder;
            TestedVersion.Text = $"Tested with FFmpeg {settings.TestedVersion}. Other builds may be incompatible.";
            SourceLabel.Text = $"FFmpeg {version} · Windows {AppConstants.Architecture} shared · GPLv3";
            SourceDetail.Text = $"From {AppConstants.FFmpegRepository} on GitHub";
            Instructions.Visibility = Visibility.Visible;
            Actions.Visibility = installation.UserFolder != null && failedFolder == null ? Visibility.Visible : Visibility.Collapsed;
            var copy = $"Copy {AppConstants.FFmpegExecutable}, {AppConstants.FFprobeExecutable} and the DLLs from the shared ZIP's bin folder to the path above.";
            CopyInstructions.Visibility = Visibility.Visible;
            if (failedFolder != null)
            {
                // Flyleaf can leave DLLs in use until the process exits.
                if (failedFolder == settings.ExistingFolder)
                {
                    CopyInstructions.Visibility = Visibility.Collapsed;
                    ShowError($"Could not load FFmpeg. Close {Title}. If {nameof(FFmpegSettings.ExistingFolder)} in {SettingsPaths.DefaultFileHint} points to this folder, remove that setting. Restart {Title} to try another build.");
                }
                else if (failedFolder == installation.MachineFolder)
                {
                    CopyInstructions.Visibility = Visibility.Collapsed;
                    ShowError($"Could not load FFmpeg. Close {Title}. Ask an administrator to repair the shared build, then restart {Title}.");
                }
                else
                {
                    ShowError($"Could not load FFmpeg. Close {Title}, replace the FFmpeg files in the folder below, then restart {Title}.");
                    CopyInstructions.Text = $"Close {Title}. {copy} Restart {Title}.";
                }

                return;
            }

            CopyInstructions.Text = $"{copy} Then select Retry.";
            if (installation.UserFolder == null)
            {
                ShowError("For automatic setup, restart without administrator rights.");
            }
            else if (retryAttempt)
            {
                ShowError("No compatible build found. Choose a shared build or try the tested version.");
            }
        }

        private async void OnInstall(object sender, RoutedEventArgs args)
        {
            if (_download != null || _installation?.UserFolder is not { } folder)
            {
                return;
            }

            using var download = new FFmpegDownloader(Client);
            _download = download;
            SetDownloading(true);
            Failure.Visibility = Visibility.Collapsed;
            Status.Text = "Checking the release on GitHub…";
            Status.Visibility = Visibility.Visible;
            var progress = new Progress<FFmpegDownloadProgress>(update =>
            {
                if (_download != download || download.IsCancellationRequested)
                {
                    return;
                }

                Progress.IsIndeterminate = update.Received == update.Total;
                Progress.Maximum = update.Total;
                Progress.Value = update.Received;
                Status.Text = Progress.IsIndeterminate
                    ? $"Checking and installing FFmpeg {update.Version}…"
                    : $"Downloading FFmpeg {update.Version} · {(double)update.Received / update.Total:P0}";
            });

            Version? installed = null;
            try
            {
                installed = await download.InstallAsync(_installation.Settings.DownloadVersion, folder, progress);
            }
            catch (OperationCanceledException)
            {
                Status.Text = download.IsCancellationRequested ? "Download canceled." : "Download timed out. Try again.";
            }
            catch (InvalidDataException error)
            {
                ShowError(error.Message);
            }
            catch (HttpRequestException)
            {
                ShowError("Could not download FFmpeg from GitHub. Try again or download manually.");
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                ShowError("Could not install FFmpeg. Check the folder permissions and free space, or choose another folder.");
            }
            finally
            {
                _download = null;
                SetDownloading(false);
            }

            if (_closeRequested)
            {
                Close();
            }
            else if (installed != null)
            {
                _retry(null);
            }
        }

        private async void OnChoose(object sender, RoutedEventArgs args)
        {
            if (_download != null || _installation?.UserFolder == null)
            {
                return;
            }

            string path;
            try
            {
                var folder = await new FolderPicker(AppWindow.Id).PickSingleFolderAsync();
                if (folder == null)
                {
                    return;
                }

                path = folder.Path;
            }
            catch (COMException)
            {
                ShowError("Could not open the folder picker. Try again or install manually.");
                return;
            }

            if (!FFmpegBinaries.IsCompatible(path))
            {
                ShowError($"Choose the bin folder of a compatible Windows {AppConstants.Architecture} shared build.");
                return;
            }

            _retry(path);
        }

        private void SetDownloading(bool active)
        {
            Retry.IsEnabled = !active;
            Actions.Visibility = Retry.Visibility = active ? Visibility.Collapsed : Visibility.Visible;
            Cancel.Visibility = Progress.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
            Cancel.IsEnabled = active;
            Progress.IsIndeterminate = active;
        }

        private void ShowError(string message)
        {
            Status.Visibility = Visibility.Collapsed;
            Failure.Text = message;
            Failure.Visibility = Visibility.Visible;
        }

        private void OnCancel(object sender, RoutedEventArgs args)
        {
            Cancel.IsEnabled = false;
            Status.Text = "Canceling…";
            _download?.Cancel();
        }

        private void RequestClose()
        {
            if (_download == null)
            {
                Close();
                return;
            }

            _closeRequested = true;
            _download.Cancel();
        }

        private void OnLoaded(object sender, RoutedEventArgs args)
        {
            var scale = ((FrameworkElement)sender).XamlRoot.RasterizationScale;
            AppWindow.ResizeClient(new SizeInt32((int)(AppConstants.FFmpegSetupWidth * scale), (int)(AppConstants.FFmpegSetupHeight * scale)));
        }

        private void OnClose(object sender, RoutedEventArgs args) => RequestClose();
    }
}
