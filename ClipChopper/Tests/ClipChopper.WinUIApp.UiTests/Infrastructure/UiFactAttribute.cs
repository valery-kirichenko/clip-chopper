using Xunit;
using Xunit.Sdk;

namespace ClipChopper.WinUIApp.UiTests.Infrastructure;

[TraitDiscoverer(DesktopTraitDiscoverer.TypeName, DesktopTraitDiscoverer.AssemblyName)]
public sealed class UiFactAttribute : FactAttribute, ITraitAttribute
{
    public UiFactAttribute()
    {
        Skip = UiEnvironment.SkipReason;
    }
}
