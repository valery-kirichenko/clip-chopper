using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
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
            EncoderCheck encoders,
            Func<Task<ExportPreview>> preview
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
            PreviewPage.SetPreview(preview);
            Pages.SelectionChanged += async (_, _) =>
            {
                PageScroll.ChangeView(null, 0, null, true);
                OutputPage.ShowShareMode(preferences.Settings);
                if (PreviewTab.IsSelected)
                {
                    await PreviewPage.RefreshAsync();
                }
                else
                {
                    PreviewPage.Invalidate();
                }
            };
            Closed += (_, _) =>
            {
                PreviewPage.Invalidate();
                preferences.SaveNaming();
            };
        }

        internal void InvalidatePreview()
        {
            if (PreviewTab.IsSelected)
            {
                PreviewPage.Invalidate();
            }
        }

        internal void ShowCrop(bool enabled)
        {
            InvalidatePreview();
            OutputPage.IsCropping = enabled;
            OutputPage.ShowShareMode(_preferences.Settings);
        }
    }
}
