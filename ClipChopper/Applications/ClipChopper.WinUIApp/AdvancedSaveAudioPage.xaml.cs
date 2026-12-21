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
        Tracks.ItemsSource = tracks;
        var audio = draft.Settings.Audio;
        CopyTracks.IsChecked = audio.Mode == AudioMode.Copy;
        MixTracks.IsChecked = audio.Mode == AudioMode.Mix;
        ChooseTracks.IsChecked = audio.Mode == AudioMode.Selected;
        var applyingMode = false;
        ApplyMode(audio.Mode);

        CopyTracks.Checked += (_, _) => ApplyMode(AudioMode.Copy);
        MixTracks.Checked += (_, _) => ApplyMode(AudioMode.Mix);
        ChooseTracks.Checked += (_, _) => ApplyMode(AudioMode.Selected);
        Tracks.Items.VectorChanged += (_, _) => ApplyMode(draft.Settings.Audio.Mode);
        Tracks.SelectionChanged += (_, _) =>
        {
            if (!applyingMode)
            {
                ReadSelection(draft.Settings.Audio.Mode);
            }
        };

        void ReadSelection(AudioMode mode)
        {
            var indices = Tracks.SelectedItems.Cast<AudioTrack>().Select(track => track.StreamIndex).ToArray();
            draft.SetAudio(new AudioSelection(mode, indices));
            UpdateSelectAll();
        }

        void ApplyMode(AudioMode mode)
        {
            TrackSelection.Visibility = mode == AudioMode.Copy ? Visibility.Collapsed : Visibility.Visible;
            SelectionHint.Text = mode == AudioMode.Mix
                ? "Each new mix starts with all tracks. Clear all tracks to mute this copy."
                : "Track choices apply once. If you save this mode as the default, Quick Save makes a silent share copy.";
            applyingMode = true;
            if (mode == AudioMode.Mix)
            {
                Tracks.SelectAll();
            }
            else
            {
                Tracks.SelectedItems.Clear();
            }

            applyingMode = false;
            ReadSelection(mode);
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
