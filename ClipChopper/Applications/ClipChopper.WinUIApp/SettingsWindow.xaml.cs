using System;
using System.Reflection;
using ClipChopper.Configuration;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ClipChopper.WinUIApp;

public sealed partial class SettingsWindow : Window
{
    private readonly AdvancedSavePreferences _preferences;

    internal event Action<UserSettings>? PreferencesReset;

    internal SettingsWindow(AdvancedSavePreferences preferences)
    {
        _preferences = preferences;
        InitializeComponent();
        WindowTitleBar.Title = Title;
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(WindowTitleBar);

        Product.Text = AppConstants.DisplayName;
        var assembly = typeof(SettingsWindow).Assembly;
        var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? assembly.GetName().Version?.ToString();
        ProductVersion.Text = version == null ? "Version unavailable" : $"Version {version.Split('+')[0]}";

        Pages.SizeChanged += (_, args) =>
        {
            var wide = args.NewSize.Width > 550;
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

        PreferencesReset?.Invoke(defaults);
        ResetStatus.Text = "Settings restored.";
    }
}
