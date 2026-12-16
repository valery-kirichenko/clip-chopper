using ClipChopper.Configuration;

namespace ClipChopper.WinUIApp.UiTests.Driver;

/// <summary>
/// Tells where the tests run the app. By default, the app runs on a hidden desktop.
/// Set <see cref="AppConstants.VisibleTestVariable"/> to 1 to use the desktop of the test host.
/// </summary>
public static class UiTestMode
{
    public static bool IsVisible { get; } = Environment.GetEnvironmentVariable(AppConstants.VisibleTestVariable) == "1";
}
