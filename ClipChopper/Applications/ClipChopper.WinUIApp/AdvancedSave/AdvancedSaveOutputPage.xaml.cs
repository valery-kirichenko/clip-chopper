using System;
using System.Collections.Generic;
using ClipChopper.Configuration;
using ClipChopper.Domain;
using ClipChopper.Domain.Media;
using ClipChopper.Domain.Output;
using ClipChopper.Domain.Selection;
using ClipChopper.Editing.Playback;
using ClipChopper.WinUIApp.Formatting;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;

namespace ClipChopper.WinUIApp.AdvancedSave;

public sealed partial class AdvancedSaveOutputPage : Page
{
    private IReadOnlyCollection<AudioTrack> _tracks = [];

    internal bool IsCropping { get; set; }

    public AdvancedSaveOutputPage()
    {
        InitializeComponent();
    }

    internal void SetOutput(AdvancedSaveDraft draft, WindowId owner, RecentSaveFolders recent,
        IReadOnlyCollection<AudioTrack> tracks)
    {
        _tracks = tracks;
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
        draft.Changed += (_, _) => ShowOutput(draft);
        ShareType.SelectionChanged += (_, _) =>
        {
            if (ShareType.SelectedIndex >= 0)
            {
                draft.SetShareExtension(VideoExtension.All[ShareType.SelectedIndex]);
            }
        };
        SeparateFile.Click += (_, _) => draft.SetShare(new ShareSettings(SeparateFile.IsChecked == true));
        FileTypes.SelectionChanged += (_, _) =>
        {
            var index = FileTypes.SelectedIndex;
            if (index < 0)
            {
                return;
            }

            VideoExtension? extension = index > 0 ? VideoExtension.All[index - 1] : null;
            draft.SetOutputExtension(extension);
        };

        ShowFolders(settings.OutputFolder, recent);
        FolderChoices.DropDownOpened += (_, _) => ShowFolders(draft.Settings.OutputFolder, recent);
        FolderChoices.SelectionChanged += (_, _) =>
        {
            if (FolderChoices.SelectedItem is ComboBoxItem { Tag: SaveFolder folder } && folder != draft.Settings.OutputFolder)
            {
                FolderError.Visibility = Visibility.Collapsed;
                draft.SetOutputFolder(folder);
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
        MainCard.Visibility = mode == SaveMode.Trim ? Visibility.Collapsed : Visibility.Visible;
        TrimCard.Visibility = mode == SaveMode.ShareOnly ? Visibility.Collapsed : Visibility.Visible;
        SeparateFile.IsChecked = mode == SaveMode.TrimAndShare;

        var trimVideo = IsCropping ? $"Crop and encode with {EditorDefaults.CropEncoder.DisplayName}" : "Copy video";
        var trimAudio = _tracks.Count == 0 ? "No audio" : "Keep all audio tracks";
        TrimHint.Text = $"{trimVideo} · {trimAudio}";
        if (mode == SaveMode.Trim)
        {
            return;
        }

        var video = settings.Video.Reencode switch
        {
            true when IsCropping => "Crop and encode from the marked frame",
            true => "Encode from the marked frame",
            false when IsCropping => trimVideo,
            false => "Copy video · May start at an earlier keyframe",
        };
        var audio = settings.Audio;
        var sound = audio.Mode switch
        {
            _ when _tracks.Count == 0 => "No audio",
            AudioMode.Copy => trimAudio,
            _ when audio.StreamIndices is { Count: 0 } => "No audio",
            AudioMode.Mix => $"Mix to {new ContainerRules(settings.ShareExtension).MixFormat}",
            _ => "Keep selected audio tracks",
        };
        ShareHint.Text = $"{video} · {sound}";
    }

    private void ShowOutput(AdvancedSaveDraft draft)
    {
        var settings = draft.Settings;
        ShowShareMode(settings);
        ToolTipService.SetToolTip(FolderChoices, SavingSummary.Folder(settings));
    }
}
