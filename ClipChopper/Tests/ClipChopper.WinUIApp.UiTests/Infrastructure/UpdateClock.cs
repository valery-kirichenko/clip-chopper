namespace ClipChopper.WinUIApp.UiTests.Infrastructure;

internal sealed class UpdateClock(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;

    public void Advance(TimeSpan by) => now += by;
}
