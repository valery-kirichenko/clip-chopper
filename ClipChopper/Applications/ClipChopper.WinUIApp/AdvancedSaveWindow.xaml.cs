using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using ClipChopper.Configuration;
using ClipChopper.Editing;
using Microsoft.UI.Xaml;

namespace ClipChopper.WinUIApp;

public sealed partial class AdvancedSaveWindow : Window
{
    internal AdvancedSaveDraft Draft { get; }
    internal event Action<AdvancedSaveWindow>? SaveRequested;

    internal AdvancedSaveWindow(
        AdvancedSavePreferences preferences,
        ObservableCollection<AudioTrack> audioTracks,
        EncoderCheck encoders,
        Func<Task<ExportPreview>> preview
    )
    {
        Draft = preferences.CreateDraft();
        InitializeComponent();
        WindowTitleBar.Title = Title;
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(WindowTitleBar);
        AudioPage.SetTracks(Draft, audioTracks);
        VideoPage.SetProfile(Draft);
        VideoPage.ShowEncoders(encoders);
        OutputPage.SetOutput(Draft, AppWindow.Id);
        PreviewPage.SetPreview(preview);
        Pages.SelectionChanged += async (_, _) =>
        {
            PageScroll.ChangeView(null, 0, null, true);
            OutputPage.ShowShareMode(Draft.Settings);
            if (PreviewTab.IsSelected)
            {
                await PreviewPage.RefreshAsync();
            }
            else
            {
                PreviewPage.Invalidate();
            }
        };
        Draft.Changed += (_, _) =>
        {
            SaveStatus.Visibility = Visibility.Collapsed;
            InvalidatePreview();
        };
        SaveDefault.Click += (_, _) =>
        {
            if (ValidateNames())
            {
                var message = preferences.TrySaveAsDefault(Draft)
                    ? "Quick Save defaults saved."
                    : $"Could not update {SettingsFile.FileName}. Quick Save still uses the previous settings.";
                ShowStatus(message);
            }
        };
        SaveOnce.Click += (_, _) =>
        {
            if (ValidateNames())
            {
                SaveRequested?.Invoke(this);
            }
        };
        Cancel.Click += (_, _) => Close();
        Closed += (_, _) => PreviewPage.Invalidate();
    }

    private bool ValidateNames()
    {
        if (Draft.NamingError is not { } error)
        {
            return true;
        }

        ShowStatus(error);
        return false;
    }

    internal void ShowStatus(string message)
    {
        SaveStatus.Text = message;
        SaveStatus.Visibility = Visibility.Visible;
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
        OutputPage.ShowShareMode(Draft.Settings);
    }
}
