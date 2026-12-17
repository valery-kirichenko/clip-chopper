using Xunit.Abstractions;
using Xunit.Sdk;

namespace ClipChopper.WinUIApp.UiTests.Infrastructure;

public sealed class DesktopTraitDiscoverer : ITraitDiscoverer
{
    internal const string AssemblyName = "ClipChopper.WinUIApp.UiTests";
    internal const string TypeName = AssemblyName + ".Infrastructure." + nameof(DesktopTraitDiscoverer);

    public IEnumerable<KeyValuePair<string, string>> GetTraits(IAttributeInfo traitAttribute)
    {
        yield return new("RequiresDesktop", "true");
    }
}
