using Windows.Win32;
using Windows.Win32.Foundation;

namespace ClipChopper.WinUIApp.UiTests.Platform;

internal sealed class HiddenDesktop : IDisposable
{
    private HiddenDesktop(CloseDesktopSafeHandle handle, string name)
    {
        Handle = handle;
        Name = name;
    }

    public CloseDesktopSafeHandle Handle { get; }

    public string Name { get; }

    public string StartupName => @"WinSta0\" + Name;

    public static HiddenDesktop Create()
    {
        var name = $"ClipChopperUiTest-{Guid.NewGuid():N}";
        var handle = PInvoke.CreateDesktop(name, 0, (uint) GENERIC_ACCESS_RIGHTS.GENERIC_ALL, null);
        if (handle.IsInvalid)
        {
            throw Win32Errors.CreateFromLastCall(nameof(PInvoke.CreateDesktop));
        }

        return new HiddenDesktop(handle, name);
    }

    public void Dispose()
    {
        Handle.Dispose();
    }
}
