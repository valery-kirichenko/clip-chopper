using System;
using System.Collections.Generic;
using System.Net.Http;
using ClipChopper.Configuration;
using ClipChopper.Domain;
using ClipChopper.WinUIApp.CommandLine;
using ClipChopper.WinUIApp.Editor;
using ClipChopper.WinUIApp.Interop;
using ClipChopper.WinUIApp.Updates;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace ClipChopper.WinUIApp.Startup;

internal sealed class StartupSession(LaunchOptions options, bool elevated)
{
    public bool Elevated { get; } = elevated;
    public SettingsPaths Paths { get; } = SettingsPaths.ForProcess(options.UiTest, elevated);
    public LaunchTheme? Theme { get; } = options.Theme;
    public string? OpenFile { get; } = options.OpenFile;
    public Action<Window> ShowWindow { get; } = options.UiTest ? NoActivateWindow.Show : window => window.Activate();
    public PlaybackControls Playback { get; } = new(options.UiTest, options.ExposeRange);
    public IReadOnlyList<string> EncoderCandidates { get; } = options.UiTest ? VideoSettings.SoftwareEncoders : VideoSettings.Encoders;

    public UpdateSession CreateUpdates(SettingsFile file, UpdateSettings settings)
    {
        HttpMessageHandler transport = options.UiTest
            ? new OfflineReleases(Paths.SettingsDirectory)
            : new HttpClientHandler { AllowAutoRedirect = false };
        return new UpdateSession(file, settings, Paths.SettingsDirectory, transport);
    }

    public void ScheduleUpdates(Window window, UpdateSession updates)
    {
        if (!options.UiTest)
        {
            window.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, updates.Start);
        }
    }
}
