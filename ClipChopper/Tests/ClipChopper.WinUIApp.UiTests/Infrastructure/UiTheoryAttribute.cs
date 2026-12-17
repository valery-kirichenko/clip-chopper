using Xunit;
using Xunit.Sdk;

namespace ClipChopper.WinUIApp.UiTests.Infrastructure;

[TraitDiscoverer(DesktopTraitDiscoverer.TypeName, DesktopTraitDiscoverer.AssemblyName)]
public sealed class UiTheoryAttribute : TheoryAttribute, ITraitAttribute
{
    public UiTheoryAttribute()
    {
        Skip = UiEnvironment.SkipReason;
    }
}
