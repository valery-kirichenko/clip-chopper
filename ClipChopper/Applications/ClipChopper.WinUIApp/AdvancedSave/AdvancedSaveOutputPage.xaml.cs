using System;
using ClipChopper.Configuration;
using ClipChopper.Domain;
using ClipChopper.Domain.Media;
using ClipChopper.Domain.Output;
using ClipChopper.Domain.Selection;
using ClipChopper.WinUIApp.Formatting;
using Microsoft.UI;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;

namespace ClipChopper.WinUIApp.AdvancedSave;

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
            ShareType.Items.Add(extension.Label);
            if (extension == settings.ShareExtension)
            {
                ShareType.SelectedIndex = ShareType.Items.Count - 1;
            }

            FileTypes.Items.Add(extension.Label);
            if (extension == settings.OutputExtension)
            {
                FileTypes.SelectedIndex = FileTypes.Items.Count - 1;
            }
        }

        ShowOutput(draft);
        ShareType.SelectionChanged += (_, _) =>
        {
            if (ShareType.SelectedIndex >= 0)
            {
                draft.SetShareExtension(VideoExtension.All[ShareType.SelectedIndex]);
                ShowOutput(draft);
            }
        };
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
        var audioOnly = !settings.Video.Reencode && mode != SaveMode.Trim;
        SeparateFile.Content = audioOnly ? "Also save a trim with all audio" : "Write the compressed file separately";
        AutomationProperties.SetName(ShareType, audioOnly ? "Main file type" : "Compressed file type");
        SeparateFile.IsEnabled = mode != SaveMode.Trim;
        SeparateFile.IsChecked = mode == SaveMode.TrimAndShare;
        FileTypes.IsEnabled = mode != SaveMode.ShareOnly;
        ShareType.IsEnabled = mode != SaveMode.Trim;
        var format = settings.ShareExtension.Label;
        var file = settings.ShareExtension == VideoExtension.WebM ? "a WebM" : $"an {format}";
        ShareHint.Text = mode switch
        {
            SaveMode.Trim when IsCropping => "Save only the cropped trim. Crop requires H.264 (NVIDIA).",
            _ when audioOnly && IsCropping => $"Crop requires H.264 (NVIDIA). Apply the audio choice to the {format}.",
            _ when audioOnly => $"Copy video to {format} with the selected audio. Video may start at the preceding keyframe.",
            SaveMode.ShareOnly when IsCropping => $"Save only a cropped {format} from the original marks.",
            SaveMode.TrimAndShare when IsCropping => $"Apply the same crop to the trim and the {format} from the original marks.",
            SaveMode.Trim => "Save only the trim. Choose tracks on Audio or re-encode on Video to change the output.",
            SaveMode.ShareOnly => $"Save only {file} from the original marks.",
            SaveMode.TrimAndShare => $"Save the trim and {file}. The {format} starts at the marked frame.",
            _ => throw new ArgumentOutOfRangeException(nameof(mode)),
        };
        if (mode != SaveMode.Trim && settings.Audio.Mode == AudioMode.Mix && settings.Audio.StreamIndices is not { Count: 0 })
        {
            ShareHint.Text += $" Mix converts audio to {new ContainerRules(settings.ShareExtension).MixFormat}.";
        }
    }

    private void ShowOutput(AdvancedSaveDraft draft)
    {
        var settings = draft.Settings;
        ShowShareMode(settings);
        ToolTipService.SetToolTip(FolderChoices, SavingSummary.Folder(settings));
    }
}
