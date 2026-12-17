using Microsoft.UI.Windowing;

namespace ClipChopper.WinUIApp
{
    internal static class SecondaryWindowPlacement
    {
        public static void PlaceOnOwnerDisplay(AppWindow window, AppWindow owner, double scale, int logicalWidth, int logicalHeight)
        {
            var presenter = window.Presenter as OverlappedPresenter;
            if (presenter?.State == OverlappedPresenterState.Minimized)
            {
                presenter.Restore(false);
            }

            var display = DisplayArea.GetFromWindowId(owner.Id, DisplayAreaFallback.Nearest);
            if (window.IsVisible && DisplayArea.GetFromWindowId(window.Id, DisplayAreaFallback.None)?.DisplayId == display.DisplayId)
            {
                return;
            }

            if (presenter?.State == OverlappedPresenterState.Maximized)
            {
                presenter.Restore(false);
            }

            // WorkArea already includes the display offset in screen coordinates.
            window.MoveAndResize(WindowBounds.CenterIn(display.WorkArea, scale, logicalWidth, logicalHeight));
        }
    }
}
