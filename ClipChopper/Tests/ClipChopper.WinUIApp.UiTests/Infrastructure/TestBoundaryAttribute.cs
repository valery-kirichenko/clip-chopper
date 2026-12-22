using System.Reflection;
using Xunit.Sdk;

[assembly: ClipChopper.WinUIApp.UiTests.Infrastructure.TestBoundary]

namespace ClipChopper.WinUIApp.UiTests.Infrastructure;

public sealed class TestBoundaryAttribute : BeforeAfterTestAttribute
{
    public override void Before(MethodInfo methodUnderTest)
    {
        RunSafety.Test = $"{methodUnderTest.DeclaringType?.Name}.{methodUnderTest.Name}";
        RunSafety.ThrowIfStopped();
    }

    public override void After(MethodInfo methodUnderTest)
    {
        RunSafety.FinishTest();
    }
}
