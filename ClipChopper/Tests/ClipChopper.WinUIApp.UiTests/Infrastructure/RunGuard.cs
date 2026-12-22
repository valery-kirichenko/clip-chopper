using ClipChopper.Editing;

namespace ClipChopper.WinUIApp.UiTests.Infrastructure;

internal sealed class RunGuard
{
    private string? _failure;

    public void Observe(string? provider, int id, byte? level, string? image, long? recordId)
    {
        if (provider == "nvlddmkm" && level is 1 or 2 ||
            provider == "Application Hang" && id == 1002 && string.Equals(image, "explorer.exe", StringComparison.OrdinalIgnoreCase))
        {
            Stop($"{provider} {id} (record {recordId}).");
        }
    }

    public void Stop(string reason) => _failure ??= reason;

    public async Task<ExportResult> WaitForSaveAsync(Task<ExportResult> save, TimeSpan timeout)
    {
        try
        {
            return await save.WaitAsync(timeout);
        }
        catch (TimeoutException)
        {
            Stop($"The export did not finish within {timeout}.");
            throw;
        }
    }

    public void Check()
    {
        if (_failure != null)
        {
            throw new InvalidOperationException($"Test run stopped. {_failure}");
        }
    }
}
