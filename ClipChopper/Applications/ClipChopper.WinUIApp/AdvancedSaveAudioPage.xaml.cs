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

    internal void SetTracks(AdvancedSaveDraft draft, ObservableCollection<AudioTrack> tracks)
    {
        var audio = draft.Settings.Audio;
        Tracks.ItemsSource = tracks;
        UpdateSelectAll();
        Tracks.SelectionChanged += (_, _) =>
        {
            var indices = Tracks.SelectedItems.Cast<AudioTrack>().Select(track => track.StreamIndex).ToArray();
            draft.SelectTracks(indices);
            UpdateSelectAll();
        };

        CopyTracks.IsChecked = audio.Mode == AudioMode.Copy;
        MixTracks.IsChecked = audio.Mode == AudioMode.Mix;
        ChooseTracks.IsChecked = audio.Mode == AudioMode.Selected;
        MixSelectedTracks.IsChecked = audio.Mode == AudioMode.MixSelected;
        UpdateMode();

        CopyTracks.Checked += (_, _) => Update(AudioMode.Copy);
        MixTracks.Checked += (_, _) => Update(AudioMode.Mix);
        ChooseTracks.Checked += (_, _) => Update(AudioMode.Selected);
        MixSelectedTracks.Checked += (_, _) => Update(AudioMode.MixSelected);

        void Update(AudioMode mode)
        {
            draft.SetAudioMode(mode);
            UpdateMode();
        }

        void UpdateMode()
        {
            TrackSelection.Visibility = draft.Settings.Audio.UsesSelection ? Visibility.Visible : Visibility.Collapsed;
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
