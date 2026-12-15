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

        private void Tracks_SelectionChanged(object sender, SelectionChangedEventArgs e)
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
