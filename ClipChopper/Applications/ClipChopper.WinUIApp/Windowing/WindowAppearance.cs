using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ClipChopper.Configuration;
using ClipChopper.WinUIApp.CommandLine;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace ClipChopper.WinUIApp.Windowing;

internal sealed class WindowAppearance(SettingsFile file, AppearanceSettings initial, LaunchTheme? launchTheme)
{
    public AppearanceSettings Settings { get; private set; } = initial;
    private readonly HashSet<Window> _windows = [];

    public void Attach(Window window)
    {
        if (_windows.Add(window))
        {
            Apply(window, Settings, launchTheme);
            window.Closed += (_, _) => _windows.Remove(window);
        }
    }

    public bool TrySave(AppearanceSettings settings)
    {
        if (!file.TrySaveAppearance(settings))
        {
            return false;
        }

        ApplySaved(settings);
        return true;
    }

    public void ApplySaved(AppearanceSettings settings)
    {
        Settings = settings;
        foreach (var window in _windows)
        {
            Apply(window, settings, launchTheme);
        }
    }

    public static void MatchCaptionButtons(Window window, TitleBar header)
    {
        // Windows can use the desktop color for inactive captions even with an explicit app theme.
        void UpdateButtons(object sender, object args)
        {
            if (window.AppWindow?.TitleBar is { } caption && header.Foreground is SolidColorBrush brush)
            {
                caption.ButtonForegroundColor = brush.Color;
                caption.ButtonInactiveForegroundColor = brush.Color;
            }
        }

        header.Loaded += UpdateButtons;
        header.ActualThemeChanged += UpdateButtons;
        // The header can receive a final theme change after the native window closes.
        window.Closed += (_, _) =>
        {
            header.Loaded -= UpdateButtons;
            header.ActualThemeChanged -= UpdateButtons;
        };
    }

    public static void Apply(Window window, AppearanceSettings settings, LaunchTheme? theme)
    {
        var choice = theme switch
        {
            LaunchTheme.Light => AppTheme.Light,
            LaunchTheme.Dark => AppTheme.Dark,
            _ => settings.Theme,
        };
        var root = (FrameworkElement)window.Content;
        root.RequestedTheme = choice switch
        {
            AppTheme.Light => ElementTheme.Light,
            AppTheme.Dark => ElementTheme.Dark,
            _ => ElementTheme.Default,
        };
        window.AppWindow.TitleBar.PreferredTheme = choice switch
        {
            AppTheme.Light => TitleBarTheme.Light,
            AppTheme.Dark => TitleBarTheme.Dark,
            _ => TitleBarTheme.UseDefaultAppMode,
        };
        if (window.SystemBackdrop is MicaBackdrop mica)
        {
            mica.Kind = settings.UseMicaAlt ? MicaKind.BaseAlt : MicaKind.Base;
        }
    }

    // Dialogs live in a popup. Settings can change while the dialog is open.
    public static async Task ShowDialogAsync(ContentDialog dialog, FrameworkElement owner)
    {
        void UpdateTheme(FrameworkElement sender, object args) => dialog.RequestedTheme = sender.ActualTheme;

        dialog.XamlRoot = owner.XamlRoot;
        dialog.RequestedTheme = owner.ActualTheme;
        owner.ActualThemeChanged += UpdateTheme;
        try
        {
            await dialog.ShowAsync();
        }
        finally
        {
            owner.ActualThemeChanged -= UpdateTheme;
        }
    }
}
