using ClipChopper.WinUIApp.UiTests.Driver;

namespace ClipChopper.WinUIApp.UiTests.Tests.Cases;

public sealed class RangeEdgeCases : List<object[]>
{
    public RangeEdgeCases()
    {
        Add([RangeEdge.Start]);
        Add([RangeEdge.Stop]);
    }
}
