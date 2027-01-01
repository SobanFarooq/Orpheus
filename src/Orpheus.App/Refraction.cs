using System.Windows.Media.Effects;
using System.Windows.Media.Media3D;

namespace Orpheus;

internal sealed class GlassEffect : ShaderEffect
{
    static readonly DependencyProperty InputProperty =
        RegisterPixelShaderSamplerProperty("Input", typeof(GlassEffect), 0, SamplingMode.Bilinear);
    static readonly DependencyProperty LensProperty = DependencyProperty.Register(
        "Lens", typeof(Point4D), typeof(GlassEffect),
        new UIPropertyMetadata(new Point4D(), PixelShaderConstantCallback(0)));

    static PixelShader? shader;
    static bool failed;

    public GlassEffect()
    {
        PixelShader = shader;
        UpdateShaderValue(InputProperty);
        UpdateShaderValue(LensProperty);
    }

    internal static bool TryDraw(DrawingContext dc, ImageSource image, Rect view, Rect rect, double radius, double depth)
    {
        if (failed || (RenderCapability.Tier >> 16) == 0 ||
            !RenderCapability.IsPixelShaderVersionSupported(2, 0) ||
            System.Windows.Media.RenderOptions.ProcessRenderMode == System.Windows.Interop.RenderMode.SoftwareOnly)
            return false;

        if (shader == null)
        {
            try
            {
                var program = new PixelShader { UriSource = new Uri("pack://application:,,,/Orpheus;component/Glass.ps") };
                program.Freeze();
                shader = program;
            }
            catch (Exception ex) when (ex is IOException or InvalidOperationException or ArgumentException)
            {
                failed = true;
                return false;
            }
        }

        view.Inflate(2 * depth * view.Width / rect.Width, 2 * depth * view.Height / rect.Height);
        var effect = new GlassEffect();
        effect.SetValue(LensProperty, new Point4D(rect.Width, rect.Height, radius, depth));
        // Isolate the source so the shader never distorts labels, icons or highlights.
        var layer = new DrawingVisual { Effect = effect };
        using (var input = layer.RenderOpen())
            input.DrawRectangle(new ImageBrush(image) { Viewbox = view, Stretch = Stretch.Fill }, null, rect);
        var root = new ContainerVisual();
        root.Children.Add(layer);
        dc.DrawRectangle(new VisualBrush(root) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = rect }, null, rect);
        return true;
    }
}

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
            double depth = Math.Min(r * .42, 11);
            dc.PushOpacity(video ? .52 : .63);
            if (!GlassEffect.TryDraw(dc, image, view, rect, r, depth))
                DrawFallback(dc, image, view, rect, size, r, depth, video);
            dc.Pop();
        }
        DrawRim(dc, rect, r);
    }

    static void DrawFallback(DrawingContext dc, ImageSource image, Rect view, Rect rect, Size size,
        double r, double depth, bool video)
    {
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
    }

    static void DrawRim(DrawingContext dc, Rect rect, double r)
    {
        var rim = new LinearGradientBrush { StartPoint = new(.15, 0), EndPoint = new(.85, 1) };
        rim.GradientStops.Add(new(Colors.White, 0));
        rim.GradientStops.Add(new(Color.FromArgb(20, 210, 235, 255), .32));
        rim.GradientStops.Add(new(Color.FromArgb(5, 255, 255, 255), .63));
        rim.GradientStops.Add(new(Color.FromArgb(190, 238, 251, 255), 1));
        rect.Inflate(-1.5, -1.5);
        dc.DrawRoundedRectangle(null, new Pen(rim, 2), rect, r - 1.5, r - 1.5);
    }
}
