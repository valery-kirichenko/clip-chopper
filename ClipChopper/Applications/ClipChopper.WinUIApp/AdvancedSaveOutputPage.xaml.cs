using System;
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

        internal void SetOutput(AdvancedSavePreferences preferences, WindowId owner)
        {
            var settings = preferences.Settings;
            FileTypes.Items.Add("Same as source");
            FileTypes.SelectedIndex = 0;
            foreach (var extension in VideoExtension.All)
            {
                FileTypes.Items.Add(extension.Label);
                if (extension == settings.OutputExtension)
                {
                    FileTypes.SelectedIndex = FileTypes.Items.Count - 1;
                }
            }

            SeparateFile.IsChecked = settings.Share.SeparateFile;
            ShareSource.SelectedIndex = settings.Share.UseTrimmedFile ? 1 : 0;
            SetNames(preferences);
            ShowOutput(preferences);
            SeparateFile.Click += (_, _) => SaveShare();
            ShareSource.SelectionChanged += (_, _) => SaveShare();
            FileTypes.SelectionChanged += (_, _) =>
            {
                var index = FileTypes.SelectedIndex;
                if (index < 0)
                {
                    return;
                }

                VideoExtension? extension = index > 0 ? VideoExtension.All[index - 1] : null;
                preferences.SetOutputExtension(extension);
                ShowOutput(preferences);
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
                    preferences.SetOutputFolder(path);
                    ShowOutput(preferences);
                }
            };
            UseSourceFolder.Click += (_, _) =>
            {
                FolderError.Visibility = Visibility.Collapsed;
                preferences.SetOutputFolder(null);
                ShowOutput(preferences);
            };

            void SaveShare()
            {
                var share = new ShareSettings(SeparateFile.IsChecked == true, ShareSource.SelectedIndex == 1);
                preferences.SetShare(share);
                ShowOutput(preferences);
            }
        }

        private void SetNames(AdvancedSavePreferences preferences)
        {
            var naming = preferences.Settings.Naming;
            TrimTemplate.Text = naming.TrimTemplate;
            ShareTemplate.Text = naming.ShareTemplate;
            DuplicateSuffix[] suffixes = [DuplicateSuffix.Parentheses, DuplicateSuffix.Underscore];
            DuplicateSuffixBox.SelectedIndex = Array.IndexOf(suffixes, naming.Suffix);
            TrimTemplate.TextChanged += (_, _) => UpdateNames();
            ShareTemplate.TextChanged += (_, _) => UpdateNames();
            TrimTemplate.LostFocus += (_, _) => CommitNames();
            ShareTemplate.LostFocus += (_, _) => CommitNames();
            DuplicateSuffixBox.SelectionChanged += (_, _) =>
            {
                UpdateNames();
                CommitNames();
            };

            void UpdateNames()
            {
                var index = DuplicateSuffixBox.SelectedIndex;
                var suffix = index < 0 ? DuplicateSuffix.Unknown : suffixes[index];
                preferences.SetNaming(new NamingSettings(TrimTemplate.Text, ShareTemplate.Text, suffix));
                ShowNamingError(preferences);
            }

            void CommitNames()
            {
                preferences.SaveNaming();
                ShowOutput(preferences);
            }
        }

        private void ShowNamingError(AdvancedSavePreferences preferences)
        {
            var error = preferences.NamingError;
            NamingError.Text = error ?? string.Empty;
            NamingError.Visibility = error == null ? Visibility.Collapsed : Visibility.Visible;
        }

        internal void ShowShareMode(AdvancedSaveSettings settings)
        {
            var mode = settings.Mode(IsCropping);
            SeparateFile.IsEnabled = mode is not (SaveMode.Trim or SaveMode.Crop);
            ShareSource.Visibility = mode is SaveMode.TrimAndShare or SaveMode.ShareFromTrim ? Visibility.Visible : Visibility.Collapsed;
            FileTypes.IsEnabled = mode != SaveMode.ShareOnly;
            ShareHint.Text = mode switch
            {
                SaveMode.Crop => "Save only the cropped video in the trim file type.",
                SaveMode.Trim => "Keep as is saves only the trim. Choose Re-encode on the Video tab to create an MP4.",
                SaveMode.ShareOnly => "Save only an MP4 from the original marks.",
                SaveMode.ShareFromTrim => "Save the trim and an MP4. Both can start at an earlier keyframe.",
                SaveMode.TrimAndShare => "Save the trim and an MP4. The MP4 starts at the marked frame.",
                _ => throw new ArgumentOutOfRangeException(nameof(mode)),
            };
        }

        private void ShowOutput(AdvancedSavePreferences preferences)
        {
            var settings = preferences.Settings;
            ShowShareMode(settings);
            ShowNamingError(preferences);
            OutputFolder.Text = settings.OutputFolder ?? "Same folder as the source video";
            UseSourceFolder.IsEnabled = settings.OutputFolder != null;
            var failed = preferences.HasUnsavedOutput;
            SaveError.Visibility = failed ? Visibility.Visible : Visibility.Collapsed;
            SaveHint.Visibility = failed ? Visibility.Collapsed : Visibility.Visible;
        }
    }
}
