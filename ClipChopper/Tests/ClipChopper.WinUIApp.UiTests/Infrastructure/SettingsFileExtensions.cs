using ClipChopper.Configuration;

namespace ClipChopper.WinUIApp.UiTests.Infrastructure;

internal static class SettingsFileExtensions
{
    public static AppSettings LoadAsUser(this SettingsFile file) => file.Load(elevated: false);
}
