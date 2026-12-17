using System;
using System.Collections.Generic;
using ClipChopper.Configuration;
using ClipChopper.Domain;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;

namespace ClipChopper.WinUIApp
{
    public sealed partial class AdvancedSaveOutputPage : Page
    {
        internal bool IsCropping { get; set; }

        public AdvancedSaveOutputPage()
        {
            InitializeComponent();
            SaveError.Text = $"{AppConstants.DisplayName} could not update {SettingsFile.FileName}. This choice applies only until you exit.";
            SaveHint.Text = "To choose a different location or name for one clip, select Save as.";
        }

        internal void SetOutput(
            AdvancedSaveSettings settings,
            IReadOnlyList<string> extensions,
            SettingsFile settingsFile,
            WindowId owner
        )
        {
            FileTypes.Items.Add("Same as source");
            FileTypes.SelectedIndex = 0;
            foreach (var extension in extensions)
            {
                FileTypes.Items.Add(extension[1..].ToUpperInvariant());
                if (extension == settings.OutputExtension)
                {
                    FileTypes.SelectedIndex = FileTypes.Items.Count - 1;
                }
            }

            SeparateFile.IsChecked = settings.Share.SeparateFile;
            ShareSource.SelectedIndex = settings.Share.UseTrimmedFile ? 1 : 0;
            ShowOutput(settings);
            SeparateFile.Click += (_, _) => SaveShare();
            ShareSource.SelectionChanged += (_, _) => SaveShare();
            FileTypes.SelectionChanged += (_, _) =>
            {
                var index = FileTypes.SelectedIndex;
                var extension = index > 0 ? extensions[index - 1] : null;
                if (index < 0 || extension == settings.OutputExtension)
                {
                    return;
                }

                settings.OutputExtension = extension;
                SaveOutput();
            };

            ChooseFolder.Click += async (_, _) =>
            {
                ChooseFolder.IsEnabled = false;
                FolderError.Visibility = Visibility.Collapsed;
                string? path;
                try
                {
                    path = (await new FolderPicker(owner).PickSingleFolderAsync())?.Path;
                }
                catch (Exception)
                {
                    FolderError.Visibility = Visibility.Visible;
                    return;
                }
                finally
                {
                    ChooseFolder.IsEnabled = true;
                }

                if (path != null)
                {
                    settings.OutputFolder = path;
                    SaveOutput();
                }
            };
            UseSourceFolder.Click += (_, _) =>
            {
                FolderError.Visibility = Visibility.Collapsed;
                settings.OutputFolder = null;
                SaveOutput();
            };

            void SaveShare()
            {
                var share = new ShareSettings(SeparateFile.IsChecked == true, ShareSource.SelectedIndex == 1);
                if (share != settings.Share)
                {
                    settings.Share = share;
                    settings.HasUnsavedShare = !settingsFile.TrySaveShare(share);
                    ShowOutput(settings);
                }
            }

            void SaveOutput()
            {
                settings.HasUnsavedOutput = !settingsFile.TrySaveOutput(settings.OutputExtension, settings.OutputFolder);
                ShowOutput(settings);
            }
        }

        internal void ShowShareMode(AdvancedSaveSettings settings)
        {
            var reencode = settings.Video.Reencode && !IsCropping;
            SeparateFile.IsEnabled = reencode;
            ShareSource.Visibility = reencode && settings.Share.SeparateFile ? Visibility.Visible : Visibility.Collapsed;
            FileTypes.IsEnabled = !reencode || settings.Share.SeparateFile;
            ShareHint.Text = settings.Share switch
            {
                _ when IsCropping => "Save only the cropped video in the trim file type.",
                _ when !reencode => "Keep as is saves only the trim. Choose Re-encode on the Video tab to create an MP4.",
                { SeparateFile: false } => "Save only an MP4 from the original marks.",
                { UseTrimmedFile: true } => "Save the trim and an MP4. Both can start at an earlier keyframe.",
                _ => "Save the trim and an MP4. The MP4 starts at the marked frame.",
            };
        }

        private void ShowOutput(AdvancedSaveSettings settings)
        {
            ShowShareMode(settings);
            OutputFolder.Text = settings.OutputFolder ?? "Same folder as the source video";
            UseSourceFolder.IsEnabled = settings.OutputFolder != null;
            var failed = settings.HasUnsavedOutput || settings.HasUnsavedShare;
            SaveError.Visibility = failed ? Visibility.Visible : Visibility.Collapsed;
            SaveHint.Visibility = failed ? Visibility.Collapsed : Visibility.Visible;
        }
    }
}
