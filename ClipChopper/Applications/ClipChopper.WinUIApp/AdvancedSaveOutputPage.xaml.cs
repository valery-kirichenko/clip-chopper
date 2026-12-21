using System;
using ClipChopper.Configuration;
using ClipChopper.Domain;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;

namespace ClipChopper.WinUIApp;

public sealed partial class AdvancedSaveOutputPage : Page
{
    internal bool IsCropping { get; set; }

    public AdvancedSaveOutputPage()
    {
        InitializeComponent();
    }

    internal void SetOutput(AdvancedSaveDraft draft, WindowId owner, RecentSaveFolders recent)
    {
        var settings = draft.Settings;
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

        ShowOutput(draft);
        SeparateFile.Click += (_, _) =>
        {
            draft.SetShare(new ShareSettings(SeparateFile.IsChecked == true));
            ShowOutput(draft);
        };
        FileTypes.SelectionChanged += (_, _) =>
        {
            var index = FileTypes.SelectedIndex;
            if (index < 0)
            {
                return;
            }

            VideoExtension? extension = index > 0 ? VideoExtension.All[index - 1] : null;
            draft.SetOutputExtension(extension);
            ShowOutput(draft);
        };

        ShowFolders(settings.OutputFolder, recent);
        FolderChoices.DropDownOpened += (_, _) => ShowFolders(draft.Settings.OutputFolder, recent);
        FolderChoices.SelectionChanged += (_, _) =>
        {
            if (FolderChoices.SelectedItem is ComboBoxItem { Tag: SaveFolder folder } && folder != draft.Settings.OutputFolder)
            {
                FolderError.Visibility = Visibility.Collapsed;
                draft.SetOutputFolder(folder);
                ShowOutput(draft);
            }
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

            if (path != null && IsLoaded)
            {
                var selected = recent.Remember(path);
                ShowFolders(selected, recent);
            }
        };
    }

    private void ShowFolders(SaveFolder? selected, RecentSaveFolders recent)
    {
        FolderChoices.Items.Clear();
        foreach (var folder in SaveFolder.Common)
        {
            AddFolder(folder, folder.Label);
        }

        if (selected is { IsCommon: false } custom && !recent.Contains(custom))
        {
            AddFolder(custom, custom.Label);
        }

        foreach (var folder in recent.Paths)
        {
            AddFolder(folder, $"Recent · {folder.Label}");
        }

        void AddFolder(SaveFolder folder, string label)
        {
            var item = new ComboBoxItem { Content = label, Tag = folder };
            FolderChoices.Items.Add(item);
            if (selected == folder)
            {
                FolderChoices.SelectedItem = item;
            }
        }
    }

    internal void ShowShareMode(AdvancedSaveSettings settings)
    {
        var mode = settings.Mode;
        SeparateFile.IsEnabled = mode != SaveMode.Trim;
        SeparateFile.IsChecked = mode == SaveMode.TrimAndShare;
        FileTypes.IsEnabled = mode != SaveMode.ShareOnly;
        ShareHint.Text = mode switch
        {
            SaveMode.Trim when IsCropping => "Save only the cropped trim. Crop requires H.264 (NVIDIA).",
            SaveMode.ShareOnly when IsCropping => "Save only a cropped MP4 from the original marks.",
            SaveMode.TrimAndShare when IsCropping => "Apply the same crop to the trim and the MP4 from the original marks.",
            SaveMode.Trim => "Keep as is saves only the trim. Choose Re-encode on the Video tab to create an MP4.",
            SaveMode.ShareOnly => "Save only an MP4 from the original marks.",
            SaveMode.TrimAndShare => "Save the trim and an MP4. The MP4 starts at the marked frame.",
            _ => throw new ArgumentOutOfRangeException(nameof(mode)),
        };
    }

    private void ShowOutput(AdvancedSaveDraft draft)
    {
        var settings = draft.Settings;
        ShowShareMode(settings);
        ToolTipService.SetToolTip(FolderChoices, SavingSummary.Folder(settings));
    }
}
