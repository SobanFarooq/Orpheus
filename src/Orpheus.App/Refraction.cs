namespace Orpheus;

// Sample only the backing image. The control's content is drawn above the lens.
public sealed class GlassLens : FrameworkElement
{
    public double Radius { get; set; } = 27;
    MainWindow? owner;
    public GlassLens()
    {
        IsHitTestVisible = false;
        Loaded += (_, _) =>
        {
            owner = Application.Current.MainWindow as MainWindow;
            owner?.Lenses.Add(this);
            InvalidateVisual();
        };
        Unloaded += (_, _) => { owner?.Lenses.Remove(this); owner = null; };
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (owner != null && IsVisible) owner.DrawLens(this, dc, RenderSize, Radius);
    }
}

public partial class MainWindow
{
    internal readonly HashSet<GlassLens> Lenses = [];
    bool ClearGlass => !SystemParameters.HighContrast && prefs.GetValueOrDefault("solid") != "yes";

    void RefreshLenses(bool videoOnly = false)
    {
        foreach (var lens in Lenses)
            if (lens.IsVisible && (!videoOnly || Overlay.IsAncestorOf(lens))) lens.InvalidateVisual();
    }

    internal void DrawLens(FrameworkElement target, DrawingContext dc, Size size, double radius)
    {
        if (!ClearGlass || size.Width < 6 || size.Height < 6) return;
        bool video = Overlay.IsAncestorOf(target);
        var host = video ? Overlay : Root;
        if (!host.IsAncestorOf(target)) return;
        bool hero = !video && Banner.IsAncestorOf(target);
        Image source = hero ? Wall : Wallpaper;
        ImageSource? image = video ? glassFrame : source.Source;
        var rect = new Rect(size);
        double r = Math.Min(radius, Math.Min(size.Width, size.Height) / 2);
        if (image != null && image.Width > 0 && image.Height > 0)
        {
            var area = target.TransformToAncestor(host).TransformBounds(rect);
            var bounds = video ? new Rect(host.RenderSize) :
                source.TransformToAncestor(host).TransformBounds(new Rect(source.RenderSize));
            double sx = bounds.Width / image.Width, sy = bounds.Height / image.Height;
            double scale = video && !(full && fill) ? Math.Min(sx, sy) : Math.Max(sx, sy);
            if (video && full) scale *= zoom;
            double w = image.Width * scale, h = image.Height * scale;
            if (w <= 0 || h <= 0 || area.IsEmpty) return;
            var view = new Rect((area.X - bounds.X + (w - bounds.Width) / 2) / w,
                (area.Y - bounds.Y + (h - bounds.Height) / 2) / h, area.Width / w, area.Height / h);
            // Nested rounded samples change magnification most quickly at the rim.
            // Each inner sample replaces the last, rather than accumulating tint.
            double depth = Math.Min(r * .42, 11);
            dc.PushOpacity(video ? .52 : .63);
            // Small keys already sit above the refracted pill. One extra curved
            // sample avoids repainting nine full layers per key on every frame.
            int steps = video ? (size.Height <= 60 ? 1 : 5) : 8;
            for (int i = 0; i <= steps; i++)
            {
                double t = i / (double)steps, inset = depth * t;
                double bend = depth * (1.7 * Math.Pow(1 - t, 3) - .32);
                var sample = view;
                sample.Inflate(bend * view.Width / size.Width, bend * view.Height / size.Height);
                var clip = rect;
                clip.Inflate(-inset, -inset);
                dc.PushClip(new RectangleGeometry(clip, r - inset, r - inset));
                dc.DrawRectangle(new ImageBrush(image) { Viewbox = sample, Stretch = Stretch.Fill }, null, rect);
                dc.Pop();
            }
            dc.Pop();
        }
        var rim = new LinearGradientBrush { StartPoint = new(.15, 0), EndPoint = new(.85, 1) };
        rim.GradientStops.Add(new(Colors.White, 0));
        rim.GradientStops.Add(new(Color.FromArgb(20, 210, 235, 255), .32));
        rim.GradientStops.Add(new(Color.FromArgb(5, 255, 255, 255), .63));
        rim.GradientStops.Add(new(Color.FromArgb(190, 238, 251, 255), 1));
        rect.Inflate(-1.5, -1.5);
        dc.DrawRoundedRectangle(null, new Pen(rim, 2), rect, r - 1.5, r - 1.5);
    }
}
