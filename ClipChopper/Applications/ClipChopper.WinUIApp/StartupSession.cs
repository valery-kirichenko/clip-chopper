using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using ClipChopper.Configuration;
using ClipChopper.Domain;
using ClipChopper.WinUIApp.CommandLine;
using ClipChopper.WinUIApp.Interop;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace ClipChopper.WinUIApp;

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

// Manual requests in an isolated editor must stay offline even when the file is missing.
file sealed class OfflineReleases(string? directory) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (directory == null)
        {
            throw new HttpRequestException();
        }

        var file = Path.Combine(directory, "test-release.json");
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(File.OpenRead(file)),
        });
    }
}
