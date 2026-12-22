using System.Collections.ObjectModel;
using System.Linq;
using ClipChopper.Configuration;
using ClipChopper.Domain.Media;
using ClipChopper.Domain.Selection;
using ClipChopper.Editing.Playback;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ClipChopper.WinUIApp.AdvancedSave;

public sealed partial class AdvancedSaveAudioPage : Page
{
    public AdvancedSaveAudioPage()
    {
        InitializeComponent();
    }

    internal void SetTracks(AdvancedSaveDraft draft, ObservableCollection<AudioTrack> tracks)
    {
        Tracks.ItemsSource = tracks;
        var loadingTracks = false;
        SelectInitialTracks();
        ShowMode();
        draft.Changed += (_, _) => ShowMode();
        CopyTracks.Checked += (_, _) => ChooseMode(AudioMode.Copy);
        MixTracks.Checked += (_, _) => ChooseMode(AudioMode.Mix);
        ChooseTracks.Checked += (_, _) => ChooseMode(AudioMode.Selected);
        Tracks.Items.VectorChanged += (_, _) => SelectInitialTracks();
        Tracks.SelectionChanged += (_, _) =>
        {
            if (!loadingTracks && draft.ActiveAudioMode != AudioMode.Copy)
            {
                draft.SetAudio(new AudioSelection(draft.ActiveAudioMode, SelectedIndices()));
                UpdateSelectAll();
            }
        };

        void SelectInitialTracks()
        {
            loadingTracks = true;
            Tracks.SelectAll();
            loadingTracks = false;
            draft.SetTrackSelection(SelectedIndices());
            UpdateSelectAll();
        }

        int[] SelectedIndices() => Tracks.SelectedItems.Cast<AudioTrack>().Select(track => track.StreamIndex).ToArray();

        void ChooseMode(AudioMode mode)
        {
            if (mode != draft.ActiveAudioMode)
            {
                draft.SetAudio(new AudioSelection(mode, draft.Settings.Audio.StreamIndices));
            }
        }

        void ShowMode()
        {
            var mode = draft.ActiveAudioMode;
            var hasAudio = Tracks.Items.Count > 0;
            CopyTracks.IsChecked = mode == AudioMode.Copy;
            MixTracks.IsChecked = mode == AudioMode.Mix;
            ChooseTracks.IsChecked = mode == AudioMode.Selected;
            MixTracks.IsEnabled = ChooseTracks.IsEnabled = hasAudio;
            AudioNote.Text = hasAudio ? "An extra trim keeps all audio tracks." : "This recording has no audio tracks.";
            TrackSelection.Visibility = hasAudio && mode != AudioMode.Copy ? Visibility.Visible : Visibility.Collapsed;
            SelectionHint.Visibility = TrackSelection.Visibility;
            var format = new ContainerRules(draft.Settings.ShareExtension).MixFormat;
            SelectionHint.Text = mode switch
            {
                AudioMode.Mix => $"Mix to {format}. Clear all for silence. As a default, mix all tracks.",
                AudioMode.Selected => "Clear all for silence. As a default, save without audio.",
                _ => string.Empty,
            };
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
