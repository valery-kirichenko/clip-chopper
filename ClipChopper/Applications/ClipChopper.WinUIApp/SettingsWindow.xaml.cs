using System;
using System.Reflection;
using ClipChopper.Configuration;
using ClipChopper.Editing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ClipChopper.WinUIApp;

public sealed partial class SettingsWindow : Window
{
    private readonly AdvancedSavePreferences _preferences;
    private readonly EditorSession _editor;
    private bool _refreshing;

    internal event Action<UserSettings>? PreferencesReset;
    internal event Action? SeekingChanged;

    internal SettingsWindow(AdvancedSavePreferences preferences, EditorSession editor)
    {
        _preferences = preferences;
        _editor = editor;
        InitializeComponent();
        WindowTitleBar.Title = Title;
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(WindowTitleBar);

        foreach (var width in EditorSettings.PaneWidths)
        {
            PaneWidth.Items.Add($"{width} px");
        }
        PreciseSeeking.ItemsSource = Enum.GetNames<SeekingMode>();
        StartupVolume.Maximum = EditorSettings.MaximumVolume;
        SaveError.Text = $"Could not update {SettingsFile.FileName}. Your settings did not change.";
        ShowEditorSettings();
        PaneWidth.SelectionChanged += (_, _) => SaveEditorSettings();
        PreciseSeeking.SelectionChanged += (_, _) => SaveEditorSettings();
        StartupVolume.ValueChanged += (_, _) => SaveEditorSettings();

        Product.Text = AppConstants.DisplayName;
        var assembly = typeof(SettingsWindow).Assembly;
        var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? assembly.GetName().Version?.ToString();
        ProductVersion.Text = version == null ? "Version unavailable" : $"Version {version.Split('+')[0]}";

        var generalIcon = GeneralTab.Icon;
        var playbackIcon = PlaybackTab.Icon;
        var aboutIcon = AboutTab.Icon;
        Pages.SizeChanged += (_, args) =>
        {
            var wide = args.NewSize.Width > 550;
            GeneralTab.Icon = wide ? generalIcon : null;
            PlaybackTab.Icon = wide ? playbackIcon : null;
            AboutTab.Icon = wide ? aboutIcon : null;
            Pages.PaneDisplayMode = wide ? NavigationViewPaneDisplayMode.Left : NavigationViewPaneDisplayMode.Top;
            Pages.IsPaneOpen = wide;
        };
        Pages.SelectionChanged += (_, _) =>
        {
            Confirmation.Visibility = Visibility.Collapsed;
            ResetStatus.Text = string.Empty;
            PageScroll.ChangeView(null, 0, null, true);
        };
    }

    private void ShowEditorSettings()
    {
        _refreshing = true;
        var settings = _editor.Settings;
        PaneWidth.SelectedItem = $"{settings.FilesPaneWidth} px";
        PreciseSeeking.SelectedItem = settings.PreciseSeeking.ToString();
        StartupVolume.Value = settings.StartupVolume;
        VolumeLevel.Text = $"{settings.StartupVolume}%";
        const int previewWidth = 1024;
        PreviewFiles.Width = new GridLength(settings.FilesPaneWidth, GridUnitType.Star);
        PreviewPlayer.Width = new GridLength(previewWidth - settings.FilesPaneWidth, GridUnitType.Star);
        _refreshing = false;
    }

    private void SaveEditorSettings()
    {
        if (_refreshing || PaneWidth.SelectedIndex < 0 || PreciseSeeking.SelectedIndex < 0)
        {
            return;
        }

        ResetStatus.Text = string.Empty;
        var previous = _editor.Settings;
        var changes = new EditorSettings
        {
            FilesPaneWidth = EditorSettings.PaneWidths[PaneWidth.SelectedIndex],
            PreciseSeeking = (SeekingMode)PreciseSeeking.SelectedIndex,
            StartupVolume = (int)StartupVolume.Value,
        };
        SaveError.Visibility = _editor.TrySave(changes) ? Visibility.Collapsed : Visibility.Visible;
        ShowEditorSettings();
        if (previous.PreciseSeeking != _editor.Settings.PreciseSeeking)
        {
            SeekingChanged?.Invoke();
        }
    }

    private void ResetPreferences_Click(object sender, RoutedEventArgs e)
    {
        ResetStatus.Text = string.Empty;
        Confirmation.Visibility = Visibility.Visible;
        CancelReset.Focus(FocusState.Programmatic);
    }

    private void CancelReset_Click(object sender, RoutedEventArgs e) => DismissConfirmation();

    private void DismissConfirmation()
    {
        Confirmation.Visibility = Visibility.Collapsed;
        ResetPreferences.Focus(FocusState.Programmatic);
    }

    private void ConfirmReset_Click(object sender, RoutedEventArgs e)
    {
        DismissConfirmation();
        if (_preferences.TryResetPreferences() is not { } defaults)
        {
            ResetStatus.Text = $"Could not update {SettingsFile.FileName}. Your settings did not change.";
            return;
        }

        _editor.ApplyDefaults(defaults.Editor);
        ShowEditorSettings();
        SaveError.Visibility = Visibility.Collapsed;
        PreferencesReset?.Invoke(defaults);
        ResetStatus.Text = "Settings restored.";
    }
}
