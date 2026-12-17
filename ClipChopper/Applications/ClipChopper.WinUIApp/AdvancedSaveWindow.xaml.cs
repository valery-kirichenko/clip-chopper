using System.Collections.Generic;
using System.Collections.ObjectModel;
using ClipChopper.Configuration;
using ClipChopper.Domain;
using Microsoft.UI.Xaml;

namespace ClipChopper.WinUIApp
{
    public sealed partial class AdvancedSaveWindow : Window
    {
        public AdvancedSaveWindow(
            AdvancedSaveSettings settings,
            IReadOnlyList<string> extensions,
            ObservableCollection<AudioTrack> audioTracks,
            SettingsFile settingsFile
        )
        {
            InitializeComponent();
            WindowTitleBar.Title = Title;
            ExtendsContentIntoTitleBar = true;
            SetTitleBar(WindowTitleBar);
            AudioPage.SetTracks(settings, audioTracks, settingsFile);
            VideoPage.SetProfile(settings, settingsFile);
            OutputPage.SetFileTypes(settings, extensions, settingsFile);
        }
    }
}
