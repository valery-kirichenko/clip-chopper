using Xunit;
using Xunit.Sdk;

namespace ClipChopper.WinUIApp.UiTests.Infrastructure;

[TraitDiscoverer(DesktopTraitDiscoverer.TypeName, DesktopTraitDiscoverer.AssemblyName)]
public sealed class AdminUiTheoryAttribute : TheoryAttribute, ITraitAttribute
{
    public AdminUiTheoryAttribute()
    {
        Skip = UiEnvironment.AdminSkipReason;
    }
}
