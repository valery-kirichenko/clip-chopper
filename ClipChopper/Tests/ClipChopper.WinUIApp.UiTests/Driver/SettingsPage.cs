using System.Drawing;
using ClipChopper.WinUIApp.UiTests.Platform;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Tools;

namespace ClipChopper.WinUIApp.UiTests.Driver;

internal sealed class SettingsPage(Window window)
{
    public IntPtr Handle { get; } = window.Properties.NativeWindowHandle.Value;
    public Rectangle Bounds => window.BoundingRectangle;

    public void Invoke(string id) => Find(id).Patterns.Invoke.Pattern.Invoke();

    public void Select(string id) => Find(id).Patterns.SelectionItem.Pattern.Select();

    public void SetTemplate(string id, string text) => Find(id).Patterns.Value.Pattern.SetValue(text);

    public void ShowNames()
    {
        var button = Find("SaveNames");
        Retry.WhileFalse(
            () =>
            {
                var scroll = Find("PageScroll").Patterns.Scroll.Pattern;
                if (scroll.VerticallyScrollable.Value)
                {
                    scroll.SetScrollPercent(-1, 100);
                }
                return !button.IsOffscreen && Bounds.Contains(button.BoundingRectangle);
            },
            UiTiming.Timeout,
            UiTiming.PollInterval,
            throwOnTimeout: true
        );
    }

    public void Choose(string id, string value)
    {
        var box = Find(id);
        box.Patterns.ExpandCollapse.Pattern.Expand();
        var item = Retry.WhileNull(
            () => box.FindFirstDescendant(factory => factory.ByName(value).And(factory.ByControlType(ControlType.ListItem))),
            UiTiming.Timeout,
            UiTiming.PollInterval,
            throwOnTimeout: false
        ).Result ?? throw new TimeoutException($"{id} did not offer '{value}'.");
        item.Patterns.SelectionItem.Pattern.Select();
    }

    public string Selection(string id) => Find(id).Patterns.Selection.Pattern.Selection.Value.Single().Name;

    public bool IsVisible(string id) => window.FindFirstDescendant(factory => factory.ByAutomationId(id)) is { IsOffscreen: false };

    public AutomationElement Find(string id)
    {
        var result = Retry.WhileNull(
            () => window.FindFirstDescendant(factory => factory.ByAutomationId(id)),
            UiTiming.Timeout,
            UiTiming.PollInterval,
            throwOnTimeout: false,
            ignoreException: true
        );
        return result.Result ?? throw new TimeoutException($"Settings did not show {id}.", result.LastException);
    }

    public void Resize(int width, int height)
    {
        var dpi = WindowDpiReader.Read(Handle);
        var target = new Size(CaptureRegions.Scale(width, dpi), CaptureRegions.Scale(height, dpi));
        window.Patterns.Transform.Pattern.Resize(target.Width, target.Height);
        Retry.WhileFalse(() => Bounds.Size == target, UiTiming.Timeout, UiTiming.PollInterval, throwOnTimeout: true);
    }

    public void Capture(string name)
    {
        // The navigation indicator can still be moving after UI Automation reports the new page.
        Thread.Sleep(TimeSpan.FromMilliseconds(500));
        using var bitmap = WindowCapture.Print(Handle, Bounds.Size);
        ClipChopperApp.Save(bitmap, name);
    }
}
