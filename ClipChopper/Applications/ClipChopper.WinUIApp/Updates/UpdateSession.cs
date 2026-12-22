using System;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using ClipChopper.Configuration;
using ClipChopper.Editing.Updates;
using Microsoft.UI.Xaml;

namespace ClipChopper.WinUIApp.Updates;

internal sealed class UpdateSession : IDisposable
{
    private readonly SettingsFile _file;
    private readonly HttpClient _http;
    private readonly UpdateChecker _checker;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromHours(1) };
    private bool _started;
    private CancellationTokenSource? _pending;
    private bool _closed;

    public string? InstalledVersion { get; }
    public UpdateSettings Settings { get; private set; }
    public UpdateResult? Result { get; private set; }
    public bool Checking => _pending != null;
    public event Action? Changed;

    public UpdateSession(SettingsFile file, UpdateSettings settings, string? directory, HttpMessageHandler transport)
    {
        _file = file;
        Settings = settings;
        var assembly = typeof(UpdateSession).Assembly;
        InstalledVersion = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
            ?? assembly.GetName().Version?.ToString(3);
        _http = new HttpClient(transport) { Timeout = TimeSpan.FromSeconds(10) };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("ClipChopper");
        var clock = TimeProvider.System;
        _checker = new UpdateChecker(new GitHubReleases(_http, clock), clock, directory, InstalledVersion);
        _timer.Tick += CheckSchedule;
    }

    public void Start()
    {
        if (_closed)
        {
            return;
        }
        _started = true;
        if (Settings.CheckDaily)
        {
            _timer.Start();
            _ = CheckAsync(true);
        }
    }

    private void CheckSchedule(object? sender, object args)
    {
        // Another editor can change the channel or turn off requests.
        var saved = _file.Load(elevated: false).UserSettings.Updates;
        if (saved != Settings)
        {
            ApplySaved(saved);
            return;
        }

        _ = CheckAsync(true);
    }

    public bool TrySetDaily(bool enabled) => ApplyChange(_file.TrySaveDailyCheck(enabled));

    public bool TrySetChannel(ReleaseChannel channel) => ApplyChange(_file.TrySaveReleaseChannel(channel));

    private bool ApplyChange(bool saved)
    {
        if (saved)
        {
            ApplySaved(_file.Load(elevated: false).UserSettings.Updates);
        }

        return saved;
    }

    public void ApplySaved(UpdateSettings settings)
    {
        var channelChanged = settings.Channel != Settings.Channel;
        Settings = settings;
        if (channelChanged || !settings.CheckDaily)
        {
            _timer.Stop();
            _pending?.Cancel();
            Result = null;
        }
        if (settings.CheckDaily && _started)
        {
            Start();
        }
        Changed?.Invoke();
    }

    public Task CheckNowAsync() => CheckAsync(false);

    private async Task CheckAsync(bool automatic)
    {
        if (_closed || Checking)
        {
            return;
        }

        using var request = new CancellationTokenSource();
        _pending = request;
        Changed?.Invoke();
        UpdateResult? result = null;
        try
        {
            result = automatic
                ? await _checker.CheckIfDueAsync(Settings, request.Token)
                : await _checker.CheckNowAsync(Settings.Channel, request.Token);
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested)
        {
        }
        finally
        {
            _pending = null;
        }

        if (_closed)
        {
            return;
        }
        if (request.IsCancellationRequested)
        {
            result = null;
        }
        Result = result ?? Result;
        Changed?.Invoke();
        if (!_closed && result?.Release is { } release)
        {
            _checker.MarkShown(release);
        }
    }

    public void Dismiss()
    {
        Result = null;
        Changed?.Invoke();
    }

    public void Dispose()
    {
        _closed = true;
        _timer.Stop();
        _timer.Tick -= CheckSchedule;
        _pending?.Cancel();
        _http.Dispose();
    }
}
