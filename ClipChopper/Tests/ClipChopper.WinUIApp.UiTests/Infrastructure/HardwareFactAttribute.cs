using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Infrastructure;

public sealed class HardwareFactAttribute : FactAttribute
{
    internal const string Variable = "CLIPCHOPPER_TEST_NVENC";

    public HardwareFactAttribute()
    {
        if (Environment.GetEnvironmentVariable(Variable) != "1")
        {
            Skip = $"This test needs a working NVIDIA encoder. Set {Variable}=1 to run it.";
        }
    }
}
