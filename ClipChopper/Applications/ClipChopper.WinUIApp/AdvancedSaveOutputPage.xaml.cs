using System.Collections.Generic;
using ClipChopper.Configuration;
using ClipChopper.Domain;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ClipChopper.WinUIApp
{
    public sealed partial class AdvancedSaveOutputPage : Page
    {
        public AdvancedSaveOutputPage()
        {
            InitializeComponent();
            SaveError.Text = $"{AppConstants.DisplayName} could not update {SettingsFile.FileName}. This choice applies only until you exit.";
            SaveHint.Text = $"{AppConstants.DisplayName} remembers this choice. You can change the file type in the Save dialog for a single clip.";
        }

        internal void SetFileTypes(AdvancedSaveSettings settings, IReadOnlyList<string> extensions, SettingsFile settingsFile)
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

            ShowSaveStatus(settings.HasUnsavedOutput);
            FileTypes.SelectionChanged += (_, _) =>
            {
                var index = FileTypes.SelectedIndex;
                var extension = index > 0 ? extensions[index - 1] : null;
                if (index < 0 || extension == settings.OutputExtension)
                {
                    return;
                }

                settings.OutputExtension = extension;
                settings.HasUnsavedOutput = !settingsFile.TrySave(nameof(UserSettings.OutputExtension), extension);
                ShowSaveStatus(settings.HasUnsavedOutput);
            };
        }

        private void ShowSaveStatus(bool failed)
        {
            SaveError.Visibility = failed ? Visibility.Visible : Visibility.Collapsed;
            SaveHint.Visibility = failed ? Visibility.Collapsed : Visibility.Visible;
        }
    }
}
