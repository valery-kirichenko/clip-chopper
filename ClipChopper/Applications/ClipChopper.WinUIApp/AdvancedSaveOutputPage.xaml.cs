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

    internal void SetOutput(AdvancedSaveDraft draft, WindowId owner)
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
                draft.SetOutputFolder(path);
                ShowOutput(draft);
            }
        };
        UseSourceFolder.Click += (_, _) =>
        {
            FolderError.Visibility = Visibility.Collapsed;
            draft.SetOutputFolder(null);
            ShowOutput(draft);
        };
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
        OutputFolder.Text = SavingSummary.Folder(settings);
        UseSourceFolder.IsEnabled = settings.OutputFolder != null;
    }
}
