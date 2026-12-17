using System.Xml.Linq;
using ClipChopper.Configuration;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests;

[Collection("UI")]
public sealed class PlayerLabelTests
{
    private readonly TestClipFixture _clip;

    public PlayerLabelTests(TestClipFixture clip)
    {
        _clip = clip;
    }

    [UiFact]
    public void ShowsTheProductNameWithoutAPreviewLabel()
    {
        using var app = _clip.OpenInApp();
        Assert.NotNull(app.Window.FindFirstDescendant(cf => cf.ByName(AppConstants.ProductName)));
        Assert.Null(app.Window.FindFirstDescendant(cf => cf.ByName("Preview")));
    }

    [UiFact]
    public void DescribesTheMarkAndCropButtons()
    {
        using var app = _clip.OpenInApp();
        var buttons = new[] { app.Page.StartFragmentButton, app.Page.EndFragmentButton, app.Page.CropButton };
        Assert.Contains("start", app.Page.StartFragmentButton.Name, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("end", app.Page.EndFragmentButton.Name, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("crop", app.Page.CropButton.Name, StringComparison.OrdinalIgnoreCase);

        // WinUI does not expose a closed tooltip through UI Automation. Keep the desktop cursor untouched.
        var path = Path.Combine(TestPaths.TestProjectDir, "..", "..", "Applications", "ClipChopper.WinUIApp", "MainWindow.xaml");
        var markup = XDocument.Load(path);
        XNamespace xaml = "http://schemas.microsoft.com/winfx/2006/xaml";
        foreach (var button in buttons)
        {
            var control = markup.Descendants().Single(element => (string?)element.Attribute(xaml + "Name") == button.AutomationId);
            var tooltip = control.Attribute("ToolTipService.ToolTip");
            Assert.NotNull(tooltip);
            Assert.Equal((string?)control.Attribute("AutomationProperties.Name"), tooltip.Value);
            if (button.AutomationId != "CropButton")
            {
                var shortcut = Assert.Single(control.Descendants(), element => element.Name.LocalName == "KeyboardAccelerator");
                var key = button.AutomationId == app.Page.StartFragmentButton.AutomationId ? "I" : "O";
                Assert.Equal(key, shortcut.Attribute("Key")?.Value);
                Assert.Contains($"({key})", button.Name);
            }
        }
    }
}
