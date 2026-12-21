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

        SeparateFile.IsChecked = settings.Share.SeparateFile;
        ShareSource.SelectedIndex = settings.Share.UseTrimmedFile ? 1 : 0;
        SetNames(draft);
        ShowOutput(draft);
        SeparateFile.Click += (_, _) => UpdateShare();
        ShareSource.SelectionChanged += (_, _) => UpdateShare();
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

        void UpdateShare()
        {
            var share = new ShareSettings(SeparateFile.IsChecked == true, ShareSource.SelectedIndex == 1);
            draft.SetShare(share);
            ShowOutput(draft);
        }
    }

    private void SetNames(AdvancedSaveDraft draft)
    {
        var naming = draft.Settings.Naming;
        TrimTemplate.Text = naming.TrimTemplate;
        ShareTemplate.Text = naming.ShareTemplate;
        DuplicateSuffix[] suffixes = [DuplicateSuffix.Parentheses, DuplicateSuffix.Underscore];
        DuplicateSuffixBox.SelectedIndex = Array.IndexOf(suffixes, naming.Suffix);
        TrimTemplate.TextChanged += (_, _) => UpdateNames();
        ShareTemplate.TextChanged += (_, _) => UpdateNames();
        DuplicateSuffixBox.SelectionChanged += (_, _) => UpdateNames();

        void UpdateNames()
        {
            var index = DuplicateSuffixBox.SelectedIndex;
            var suffix = index < 0 ? DuplicateSuffix.Unknown : suffixes[index];
            draft.SetNaming(new NamingSettings(TrimTemplate.Text, ShareTemplate.Text, suffix));
            ShowNamingError(draft);
        }
    }

    private void ShowNamingError(AdvancedSaveDraft draft)
    {
        var error = draft.NamingError;
        NamingError.Text = error ?? string.Empty;
        NamingError.Visibility = error == null ? Visibility.Collapsed : Visibility.Visible;
    }

    internal void ShowShareMode(AdvancedSaveSettings settings)
    {
        var mode = settings.Mode;
        SeparateFile.IsEnabled = mode != SaveMode.Trim;
        ShareSource.Visibility = mode is SaveMode.TrimAndShare or SaveMode.ShareFromTrim ? Visibility.Visible : Visibility.Collapsed;
        FileTypes.IsEnabled = mode != SaveMode.ShareOnly;
        ShareHint.Text = mode switch
        {
            SaveMode.Trim when IsCropping => "Save only the cropped trim. Crop requires H.264 (NVIDIA).",
            SaveMode.ShareOnly when IsCropping => "Save only a cropped MP4 from the original marks.",
            SaveMode.ShareFromTrim when IsCropping => "Save the cropped trim and make an MP4 from that trim.",
            SaveMode.TrimAndShare when IsCropping => "Apply the same crop to the trim and the MP4 from the original marks.",
            SaveMode.Trim => "Keep as is saves only the trim. Choose Re-encode on the Video tab to create an MP4.",
            SaveMode.ShareOnly => "Save only an MP4 from the original marks.",
            SaveMode.ShareFromTrim => "Save the trim and an MP4. Both can start at an earlier keyframe.",
            SaveMode.TrimAndShare => "Save the trim and an MP4. The MP4 starts at the marked frame.",
            _ => throw new ArgumentOutOfRangeException(nameof(mode)),
        };
    }

    private void ShowOutput(AdvancedSaveDraft draft)
    {
        var settings = draft.Settings;
        ShowShareMode(settings);
        ShowNamingError(draft);
        OutputFolder.Text = settings.OutputFolder ?? "Same folder as the source video";
        UseSourceFolder.IsEnabled = settings.OutputFolder != null;
    }
}
