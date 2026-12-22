using ClipChopper.WinUIApp.UiTests.Driver;
using Xunit;
using Xunit.Sdk;

namespace ClipChopper.WinUIApp.UiTests.Infrastructure;

[TraitDiscoverer(DesktopTraitDiscoverer.TypeName, DesktopTraitDiscoverer.AssemblyName)]
public sealed class UiFactAttribute : FactAttribute, ITraitAttribute
{
    public UiFactAttribute()
        : this(hiddenOnly: false)
    {
    }

    public UiFactAttribute(bool hiddenOnly)
    {
        Skip = hiddenOnly && UiTestMode.IsVisible
            ? "This test sends activation notifications only on the hidden desktop."
            : UiEnvironment.SkipReason;
    }
}
