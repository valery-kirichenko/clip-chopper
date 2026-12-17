using System.Collections;
using System.Collections.Generic;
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
            IEnumerable audioTracks,
            SettingsFile settingsFile
        )
        {
            InitializeComponent();
            WindowTitleBar.Title = Title;
            ExtendsContentIntoTitleBar = true;
            SetTitleBar(WindowTitleBar);
            AudioPage.DataContext = audioTracks;
            VideoPage.SetProfile(settings, settingsFile);
            OutputPage.SetFileTypes(settings, extensions, settingsFile);
        }
    }
}
