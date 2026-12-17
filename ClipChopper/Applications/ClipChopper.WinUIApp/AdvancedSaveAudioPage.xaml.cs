using System.Collections.ObjectModel;
using System.Linq;
using ClipChopper.Configuration;
using ClipChopper.Domain;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ClipChopper.WinUIApp
{
    public sealed partial class AdvancedSaveAudioPage : Page
    {
        public AdvancedSaveAudioPage()
        {
            InitializeComponent();
        }

        internal void SetTracks(AdvancedSaveSettings settings, ObservableCollection<AudioTrack> tracks, SettingsFile file)
        {
            Tracks.ItemsSource = tracks;
            foreach (var track in tracks.Where(track => settings.Audio.StreamIndices.Contains(track.StreamIndex)))
            {
                Tracks.SelectedItems.Add(track);
            }

            UpdateSelectAll();
            Tracks.SelectionChanged += (_, _) =>
            {
                var indices = Tracks.SelectedItems.Cast<AudioTrack>().Select(track => track.StreamIndex).ToArray();
                settings.Audio = settings.Audio with { StreamIndices = indices };
                UpdateSelectAll();
            };

            CopyTracks.IsChecked = settings.Audio.Mode == AudioMode.Copy;
            MixTracks.IsChecked = settings.Audio.Mode == AudioMode.Mix;
            ChooseTracks.IsChecked = settings.Audio.Mode == AudioMode.Selected;
            AudioError.Text = $"{AppConstants.DisplayName} could not update {SettingsFile.FileName}. This choice applies only until you exit.";
            AudioError.Visibility = settings.HasUnsavedAudio ? Visibility.Visible : Visibility.Collapsed;

            CopyTracks.Checked += (_, _) => Save(AudioMode.Copy);
            MixTracks.Checked += (_, _) => Save(AudioMode.Mix);
            ChooseTracks.Checked += (_, _) => Save(AudioMode.Selected);

            void Save(AudioMode mode)
            {
                settings.Audio = settings.Audio with { Mode = mode };
                settings.HasUnsavedAudio = !file.TrySaveAudio(mode);
                AudioError.Visibility = settings.HasUnsavedAudio ? Visibility.Visible : Visibility.Collapsed;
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
}
