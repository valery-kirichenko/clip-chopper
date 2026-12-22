using ClipChopper.Configuration;
using ClipChopper.WinUIApp.UiTests.Driver;
using ClipChopper.WinUIApp.UiTests.Infrastructure;
using Xunit;

namespace ClipChopper.WinUIApp.UiTests.Tests.Playback;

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
        Assert.Contains("start", app.Page.StartFragmentButton.Name, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("end", app.Page.EndFragmentButton.Name, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("crop", app.Page.CropButton.Name, StringComparison.OrdinalIgnoreCase);

        Assert.Contains("(I)", app.Page.StartFragmentButton.Name);
        Assert.Contains("(O)", app.Page.EndFragmentButton.Name);
    }
}
