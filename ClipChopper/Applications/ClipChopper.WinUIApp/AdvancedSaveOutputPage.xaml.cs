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
        public AdvancedSaveOutputPage()
        {
            InitializeComponent();
            SaveError.Text = $"{AppConstants.DisplayName} could not update {SettingsFile.FileName}. This choice applies only until you exit.";
            SaveHint.Text = "Save uses this folder and file type. To choose a different location or name for one clip, select Save as.";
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

            ShowOutput(settings);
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

            void SaveOutput()
            {
                settings.HasUnsavedOutput = !settingsFile.TrySaveOutput(settings.OutputExtension, settings.OutputFolder);
                ShowOutput(settings);
            }
        }

        private void ShowOutput(AdvancedSaveSettings settings)
        {
            OutputFolder.Text = settings.OutputFolder ?? "Same folder as the source video";
            UseSourceFolder.IsEnabled = settings.OutputFolder != null;
            SaveError.Visibility = settings.HasUnsavedOutput ? Visibility.Visible : Visibility.Collapsed;
            SaveHint.Visibility = settings.HasUnsavedOutput ? Visibility.Collapsed : Visibility.Visible;
        }
    }
}
