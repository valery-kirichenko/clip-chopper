using System.Collections.Generic;
using System.Collections.ObjectModel;
using ClipChopper.Configuration;
using ClipChopper.Domain;
using Microsoft.UI.Xaml;

namespace ClipChopper.WinUIApp
{
    public sealed partial class AdvancedSaveWindow : Window
    {
        private readonly AdvancedSaveSettings _settings;

        internal AdvancedSaveWindow(
            AdvancedSaveSettings settings,
            IReadOnlyList<string> extensions,
            ObservableCollection<AudioTrack> audioTracks,
            SettingsFile settingsFile,
            EncoderCheck encoders
        )
        {
            _settings = settings;
            InitializeComponent();
            WindowTitleBar.Title = Title;
            ExtendsContentIntoTitleBar = true;
            SetTitleBar(WindowTitleBar);
            AudioPage.SetTracks(settings, audioTracks, settingsFile);
            VideoPage.SetProfile(settings, settingsFile);
            VideoPage.ShowEncoders(encoders);
            OutputPage.SetOutput(settings, extensions, settingsFile, AppWindow.Id);
            Pages.SelectionChanged += (_, _) => OutputPage.ShowShareMode(settings);
        }

        internal void ShowCrop(bool enabled)
        {
            OutputPage.IsCropping = enabled;
            OutputPage.ShowShareMode(_settings);
        }
    }
}
