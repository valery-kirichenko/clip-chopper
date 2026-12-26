using System;
using ClipChopper.Configuration;
using ClipChopper.Editing.Playback;
using ClipChopper.Editing.Updates;
using ClipChopper.WinUIApp.Updates;
using ClipChopper.WinUIApp.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ClipChopper.WinUIApp.Settings;

public sealed partial class SettingsWindow : Window
{
    private readonly AdvancedSavePreferences _preferences;
    private readonly EditorSession _editor;
    private readonly WindowAppearance _appearance;
    private readonly UpdateSession _updates;
    private bool _refreshing;

    internal event Action<UserSettings>? PreferencesReset;
    internal event Action? SeekingChanged;
    internal event Action? AdvancedSaveRequested;

    internal SettingsWindow(AdvancedSavePreferences preferences, EditorSession editor, WindowAppearance appearance, UpdateSession updates)
    {
        _preferences = preferences;
        _editor = editor;
        _appearance = appearance;
        _updates = updates;
        InitializeComponent();
        Pages.SelectedItem = GeneralTab;
        WindowTitleBar.Title = Title;
        WindowAppearance.MatchCaptionButtons(this, WindowTitleBar);
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(WindowTitleBar);
        // A minimized window can report a negative caption inset. WinUI uses it as a grid width on first layout.
        WindowTitleBar.ApplyTemplate();

        foreach (var width in EditorSettings.PaneWidths)
        {
            PaneWidth.Items.Add($"{width} px");
        }
        PreciseSeeking.ItemsSource = Enum.GetNames<SeekingMode>();
        StartupVolume.Maximum = EditorSettings.MaximumVolume;
        SaveError.Text = $"Could not update {SettingsFile.FileName}. Your settings did not change.";
        ShowEditorSettings();
        Saving.Initialize(preferences, () => AdvancedSaveRequested?.Invoke());
        preferences.ProfileSaved += Saving.ShowProfile;
        Closed += (_, _) => preferences.ProfileSaved -= Saving.ShowProfile;
        PaneWidth.SelectionChanged += (_, _) => SaveEditorSettings();
        PreciseSeeking.SelectionChanged += (_, _) => SaveEditorSettings();
        StartupVolume.ValueChanged += (_, _) => SaveEditorSettings();
        ThemeChoice.ItemsSource = Enum.GetNames<AppTheme>();
        ShowAppearance();
        ThemeChoice.SelectionChanged += (_, _) => SaveAppearance();
        UseMicaAlt.Toggled += (_, _) => SaveAppearance();

        Product.Text = AppConstants.DisplayName;
        ProductVersion.Text = updates.InstalledVersion is { } version ? $"Version {version}" : "Version unavailable";
        updates.Changed += ShowUpdates;
        Closed += (_, _) => updates.Changed -= ShowUpdates;
        ShowUpdates();
        ChannelChoice.SelectionChanged += (_, _) =>
        {
            if (!_refreshing && ChannelChoice.SelectedIndex >= 0)
            {
                var channel = ChannelChoice.SelectedIndex == 1 ? ReleaseChannel.PreRelease : ReleaseChannel.Stable;
                ShowSaveResult(_updates.TrySetChannel(channel));
            }
        };

        var generalIcon = GeneralTab.Icon;
        var playbackIcon = PlaybackTab.Icon;
        var appearanceIcon = AppearanceTab.Icon;
        var appearanceTitle = AppearanceTab.Content;
        var savingIcon = SavingTab.Icon;
        var aboutIcon = AboutTab.Icon;
        Pages.SizeChanged += (_, args) =>
        {
            var wide = args.NewSize.Width > 550;
            GeneralTab.Icon = wide ? generalIcon : null;
            PlaybackTab.Icon = wide ? playbackIcon : null;
            AppearanceTab.Icon = wide ? appearanceIcon : null;
            AppearanceTab.Content = args.NewSize.Width < 410 ? "Theme" : appearanceTitle;
            SavingTab.Icon = wide ? savingIcon : null;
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

    internal void ShowAbout() => Pages.SelectedItem = AboutTab;

    private async void CheckUpdates_Click(object sender, RoutedEventArgs e) => await _updates.CheckNowAsync();

    private void DismissUpdate_Click(object sender, RoutedEventArgs e) => _updates.Dismiss();

    private void DailyUpdates_Click(object sender, RoutedEventArgs e) =>
        ShowSaveResult(_updates.TrySetDaily(DailyUpdates.IsChecked == true));

    private void ShowSaveResult(bool saved)
    {
        SaveError.Visibility = saved ? Visibility.Collapsed : Visibility.Visible;
        ShowUpdates();
    }

    private void ShowUpdates()
    {
        _refreshing = true;
        ChannelChoice.SelectedIndex = _updates.Settings.Channel == ReleaseChannel.PreRelease ? 1 : 0;
        ChannelChoice.IsEnabled = !_updates.Checking;
        DailyUpdates.IsChecked = _updates.Settings.CheckDaily;
        _refreshing = false;
        CheckUpdates.IsEnabled = !_updates.Checking;
        var result = _updates.Result;
        var release = result?.Release;
        UpdateStatusText.Text = _updates.Checking ? "Checking GitHub…" : result?.Status switch
        {
            UpdateStatus.Current => "You have the latest version in this channel.",
            UpdateStatus.NewerBuild => "This build is newer than the latest release in this channel.",
            UpdateStatus.Available => $"Version {release?.Version} is available.",
            UpdateStatus.Offline => "Could not reach GitHub. Try again later.",
            UpdateStatus.InvalidRelease => "Could not read the latest release.",
            UpdateStatus.UnknownVersion => "Could not identify the installed version.",
            UpdateStatus.RateLimited => $"GitHub limited requests. Try again after {result.RetryAt?.ToLocalTime():g}.",
            UpdateStatus.StorageError => "Could not save the update status. Check manually.",
            _ => string.Empty,
        };
        UpdateStatusText.Visibility = UpdateStatusText.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        ViewRelease.NavigateUri = release?.Page;
        ReleaseActions.Visibility = release != null && !_updates.Checking ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ShowAppearance()
    {
        _refreshing = true;
        ThemeChoice.SelectedItem = _appearance.Settings.Theme.ToString();
        UseMicaAlt.IsOn = _appearance.Settings.UseMicaAlt;
        _refreshing = false;
    }

    private void SaveAppearance()
    {
        if (_refreshing || ThemeChoice.SelectedItem is not string theme)
        {
            return;
        }

        var choice = new AppearanceSettings { Theme = Enum.Parse<AppTheme>(theme), UseMicaAlt = UseMicaAlt.IsOn };
        SaveError.Visibility = _appearance.TrySave(choice) ? Visibility.Collapsed : Visibility.Visible;
        ShowAppearance();
    }

    private void ShowEditorSettings()
    {
        _refreshing = true;
        var settings = _editor.Settings;
        PaneWidth.SelectedItem = $"{settings.FilesPaneWidth} px";
        PreciseSeeking.SelectedItem = settings.PreciseSeeking.ToString();
        StartupVolume.Value = settings.StartupVolume;
        VolumeLevel.Text = $"{settings.StartupVolume}%";
        PreviewFiles.Width = new GridLength(settings.FilesPaneWidth, GridUnitType.Star);
        PreviewPlayer.Width = new GridLength(EditorDefaults.WindowWidth - settings.FilesPaneWidth, GridUnitType.Star);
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
        _appearance.ApplySaved(defaults.Appearance);
        _updates.ApplySaved(defaults.Updates);
        ShowAppearance();
        ShowEditorSettings();
        Saving.ShowDefaults();
        SaveError.Visibility = Visibility.Collapsed;
        PreferencesReset?.Invoke(defaults);
        ResetStatus.Text = "Settings restored.";
    }
}
