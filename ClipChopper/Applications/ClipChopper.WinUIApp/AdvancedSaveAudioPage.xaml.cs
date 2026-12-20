using System.Collections.ObjectModel;
using System.Linq;
using ClipChopper.Configuration;
using ClipChopper.Domain;
using ClipChopper.Editing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ClipChopper.WinUIApp;

public sealed partial class AdvancedSaveAudioPage : Page
{
    public AdvancedSaveAudioPage()
    {
        InitializeComponent();
    }

    internal void SetTracks(AdvancedSavePreferences preferences, ObservableCollection<AudioTrack> tracks)
    {
        var audio = preferences.Settings.Audio;
        Tracks.ItemsSource = tracks;
        foreach (var track in tracks.Where(track => audio.StreamIndices.Contains(track.StreamIndex)))
        {
            Tracks.SelectedItems.Add(track);
        }

        UpdateSelectAll();
        Tracks.SelectionChanged += (_, _) =>
        {
            var indices = Tracks.SelectedItems.Cast<AudioTrack>().Select(track => track.StreamIndex).ToArray();
            preferences.SelectTracks(indices);
            UpdateSelectAll();
        };

        CopyTracks.IsChecked = audio.Mode == AudioMode.Copy;
        MixTracks.IsChecked = audio.Mode == AudioMode.Mix;
        ChooseTracks.IsChecked = audio.Mode == AudioMode.Selected;
        MixSelectedTracks.IsChecked = audio.Mode == AudioMode.MixSelected;
        AudioError.Text = $"{AppConstants.DisplayName} could not update {SettingsFile.FileName}. This choice applies only until you exit.";
        UpdateMode();

        CopyTracks.Checked += (_, _) => Save(AudioMode.Copy);
        MixTracks.Checked += (_, _) => Save(AudioMode.Mix);
        ChooseTracks.Checked += (_, _) => Save(AudioMode.Selected);
        MixSelectedTracks.Checked += (_, _) => Save(AudioMode.MixSelected);

        void Save(AudioMode mode)
        {
            preferences.SetAudioMode(mode);
            UpdateMode();
        }

        void UpdateMode()
        {
            TrackSelection.Visibility = preferences.Settings.Audio.UsesSelection ? Visibility.Visible : Visibility.Collapsed;
            AudioError.Visibility = preferences.HasUnsavedAudio ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private void SelectAllTracks_Click(object sender, RoutedEventArgs e)
    {
        if (Tracks.Items.Count == 0)
        {
            SelectAllTracks.IsChecked = false;
            return;
        }

        if (Tracks.SelectedItems.Count < Tracks.Items.Count)
        {
            Tracks.SelectAll();
        }
        else
        {
            Tracks.SelectedItems.Clear();
        }
    }

    private void UpdateSelectAll()
    {
        var count = Tracks.SelectedItems.Count;
        SelectAllTracks.IsChecked = count switch
        {
            0 => false,
            _ when count == Tracks.Items.Count => true,
            _ => null
        };
    }
}
