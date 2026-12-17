using System.Collections.ObjectModel;
using ClipChopper.Configuration;
using ClipChopper.Editing;
using Microsoft.UI.Xaml;

namespace ClipChopper.WinUIApp
{
    public sealed partial class AdvancedSaveWindow : Window
    {
        private readonly AdvancedSavePreferences _preferences;

        internal AdvancedSaveWindow(
            AdvancedSavePreferences preferences,
            ObservableCollection<AudioTrack> audioTracks,
            EncoderCheck encoders
        )
        {
            _preferences = preferences;
            InitializeComponent();
            WindowTitleBar.Title = Title;
            ExtendsContentIntoTitleBar = true;
            SetTitleBar(WindowTitleBar);
            AudioPage.SetTracks(preferences, audioTracks);
            VideoPage.SetProfile(preferences);
            VideoPage.ShowEncoders(encoders);
            OutputPage.SetOutput(preferences, AppWindow.Id);
            Pages.SelectionChanged += (_, _) => OutputPage.ShowShareMode(preferences.Settings);
        }

        internal void ShowCrop(bool enabled)
        {
            OutputPage.IsCropping = enabled;
            OutputPage.ShowShareMode(_preferences.Settings);
        }
    }
}
