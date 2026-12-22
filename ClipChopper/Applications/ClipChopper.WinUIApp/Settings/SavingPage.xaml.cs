using System;
using ClipChopper.Configuration;
using ClipChopper.Domain.Media;
using ClipChopper.Domain.Output;
using ClipChopper.WinUIApp.Formatting;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ClipChopper.WinUIApp.Settings;

public sealed partial class SavingPage : Page
{
    private static readonly DuplicateSuffix[] Suffixes = [DuplicateSuffix.Parentheses, DuplicateSuffix.Underscore];
    private AdvancedSavePreferences _preferences = null!;

    public SavingPage()
    {
        InitializeComponent();
    }

    internal void Initialize(AdvancedSavePreferences preferences, Action openAdvancedSave)
    {
        _preferences = preferences;
        OpenAdvancedSave.Click += (_, _) => openAdvancedSave();
        HistoryDetails.Text = $"Record file paths and times in {AppConstants.HistoryFileName} beside {SettingsFile.FileName}.";
        HistoryError.Text = $"Could not update {SettingsFile.FileName}. The history setting did not change.";
        ShowDefaults();
        SaveHistory.Toggled += (_, _) =>
        {
            if (SaveHistory.IsOn == HistoryEnabled)
            {
                return;
            }

            var saved = preferences.TrySetHistoryEnabled(SaveHistory.IsOn);
            HistoryError.Visibility = saved ? Visibility.Collapsed : Visibility.Visible;
            SaveHistory.IsOn = HistoryEnabled;
        };
        TrimTemplate.TextChanged += (_, _) => ShowExamples();
        ShareTemplate.TextChanged += (_, _) => ShowExamples();
        DuplicateSuffixBox.SelectionChanged += (_, _) => ShowExamples();
        SaveNames.Click += (_, _) =>
        {
            if (preferences.TrySaveNaming(ReadNames()))
            {
                ShowExamples();
                return;
            }

            NamingError.Text = $"Could not update {SettingsFile.FileName}. Your file names did not change. Try again.";
            NamingError.Visibility = Visibility.Visible;
        };
    }

    private bool HistoryEnabled => _preferences.Settings.HistoryDirectory != null;

    internal void ShowDefaults()
    {
        var naming = _preferences.Settings.Naming;
        TrimTemplate.Text = naming.TrimTemplate;
        ShareTemplate.Text = naming.ShareTemplate;
        DuplicateSuffixBox.SelectedIndex = Array.IndexOf(Suffixes, naming.Suffix);
        SaveHistory.IsOn = HistoryEnabled;
        HistoryError.Visibility = Visibility.Collapsed;
        ShowProfile();
    }

    internal void ShowProfile()
    {
        QuickSaveProfile.Text = SavingSummary.Profile(_preferences.Settings);
        QuickSaveFolder.Text = SavingSummary.Folder(_preferences.Settings);
        ShowExamples();
    }

    private NamingSettings ReadNames()
    {
        var index = DuplicateSuffixBox.SelectedIndex;
        var suffix = index < 0 ? DuplicateSuffix.Unknown : Suffixes[index];
        return new NamingSettings(TrimTemplate.Text, ShareTemplate.Text, suffix);
    }

    private void ShowExamples()
    {
        var names = ReadNames();
        var settings = _preferences.Settings;
        var examples = names.Examples(settings.OutputExtension ?? VideoExtension.Mp4, settings.ShareExtension);
        TrimExample.Text = examples.Trim;
        ShareExample.Text = examples.Share;
        NamingError.Text = examples.Error ?? string.Empty;
        NamingError.Visibility = examples.Error == null ? Visibility.Collapsed : Visibility.Visible;
        SaveNames.IsEnabled = examples.Error == null && names != _preferences.Settings.Naming;
    }
}
