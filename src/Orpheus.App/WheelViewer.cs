using System.Diagnostics;

namespace Orpheus;

// Pixel scrolling for the sheet and music panel. Let nested controls handle the wheel first.
public sealed class WheelViewer : ScrollViewer
{
    double start, target, requested;
    long began;
    bool running;

    public WheelViewer()
    {
        IsVisibleChanged += (_, _) => { if (!IsVisible) StopWheel(); };
        Unloaded += (_, _) => StopWheel();
        PreviewMouseDown += (_, _) => StopWheel();
        PreviewKeyDown += (_, _) => StopWheel();
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        if (e.Handled || ScrollableHeight <= 0) return;
        e.Handled = true;
        int lines = SystemParameters.WheelScrollLines;
        if (lines == 0 || e.Delta == 0) return;

        const int detent = 120;
        double step = lines < 0 ? ViewportHeight : Math.Min(ViewportHeight, lines * 32d);
        double distance = -e.Delta / (double)detent * step;
        start = VerticalOffset;
        // Accumulate fast turns, but reverse immediately without paying off old movement.
        double origin = running && (target - start) * distance > 0 ? target : start;
        target = Math.Clamp(origin + distance, 0, ScrollableHeight);
        began = Stopwatch.GetTimestamp();
        if (!running)
        {
            running = true;
            CompositionTarget.Rendering += RenderWheel;
        }

        // Precision devices supply their own small steps and momentum.
        bool direct = e.Delta % detent != 0 || Window.GetWindow(this) is MainWindow { Reduced: true };
        RequestOffset(direct ? target : start + (target - start) * .3);
    }

    void RequestOffset(double offset)
    {
        requested = offset;
        ScrollToVerticalOffset(offset);
    }

    void RenderWheel(object? sender, EventArgs args)
    {
        // ScrollViewer applies queued offsets during layout. Yield to external navigation.
        if (Math.Abs(VerticalOffset - requested) > 1 || requested == target)
        {
            StopWheel();
            return;
        }
        double t = Math.Min(1, Stopwatch.GetElapsedTime(began).TotalMilliseconds / 105);
        RequestOffset(target + (start - target) * .7 * Math.Pow(1 - t, 3));
    }

    internal void StopWheel()
    {
        if (!running) return;
        CompositionTarget.Rendering -= RenderWheel;
        running = false;
    }
}
