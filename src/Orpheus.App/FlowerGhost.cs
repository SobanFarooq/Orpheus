using System.Diagnostics;
namespace Orpheus;

public partial class MainWindow
{
    readonly FlowerGhost ghost = new();

    void SetupGhost()
    {
        void Place()
        {
            var layer = VideoStage.IsVisible ? VideoGhostLayer : LibraryGhostLayer;
            if (ghost.Parent == layer) return;
            (ghost.Parent as Canvas)?.Children.Remove(ghost);
            layer.Children.Add(ghost);
        }
        Place();
        VideoStage.IsVisibleChanged += (_, _) => Place();
        ghost.ScaleForCorner = (right, bottom) =>
        {
            if (floating) return .32;
            if (VideoStage.IsVisible || right || bottom) return .54;
            double available = (LibraryGhostLayer.ActualHeight - Rail.ActualHeight) / 2 - 70;
            return Math.Clamp(available / 162, .24, .54);
        };
        ghost.Inset = (right, bottom) =>
        {
            if (!VideoStage.IsVisible) return bottom ? 16 : right ? 74 : 64;
            if (floating) return 10;
            if (!bottom) return right && Countdown.IsVisible ? 154 : 18;
            if (right && Companion.IsVisible) return Companion.Margin.Bottom + Companion.ActualHeight + 8;
            if (!right && WallClock.IsVisible) return WallClock.Margin.Bottom + WallClock.ActualHeight + 8;
            return 18;
        };
        ghost.Fade(prefs.GetValueOrDefault("ghost") != "off");
    }
}

// Vector artwork in a 154 x 162 coordinate space. Only the face, pose and
// floating accents change from frame to frame.
sealed class FlowerGhost : FrameworkElement
{
    static Geometry Shape(string path)
    {
        var g = Geometry.Parse(path); g.Freeze(); return g;
    }
    static readonly Geometry body = Shape("M 1,151 C 18,117 22,78 25,48 C 27,17 43,-1 69,0 C 98,1 111,21 109,47 C 107,82 102,120 113,149 Q 117,164 102,159 Q 94,157 85,160 Q 79,162 70,159 C 53,156 52,166 36,158 Q 26,151 14,157 Q -2,162 1,151 Z");
    static readonly Geometry pink = Shape("M 5,153 C 28,147 14,128 26,115 C 35,103 34,69 46,71 C 65,73 66,85 77,72 Q 84,64 87,50 L 110,47 L 117,167 L 4,165 Z");
    static readonly Geometry heart = Shape("M 0,5 C -20,-7 -3,-16 0,-7 C 4,-16 20,-7 0,5 Z");
    static readonly Geometry smile = Shape("M63,50 Q67,55 71,51 Q70,59 66,57 Q63,56 63,50");
    static readonly Geometry kiss = Shape("M64,49 Q72,49 68,53 Q73,57 64,57");
    static readonly Geometry pout = Shape("M61,56 Q66,50 71,56");
    static readonly Geometry happy = Shape("M47,42 Q54,29 60,42 M79,43 Q86,30 92,43");
    static readonly Geometry brows = Shape("M46,25 L60,31 M80,32 L95,27");
    static readonly Geometry arm = Shape("M108,112 C93,110 87,115 91,123 C95,129 103,124 110,121");
    static readonly Geometry leaf = Shape("M0,0 Q-10,-10 -2,-18 Q5,-12 0,0");
    static readonly Brush rose = new SolidColorBrush(Color.FromRgb(255,207,221));
    static readonly Brush petal = new SolidColorBrush(Color.FromRgb(255,220,230));
    static readonly Brush ruby = new SolidColorBrush(Color.FromRgb(255,90,139));
    static readonly Brush green = new SolidColorBrush(Color.FromRgb(143,182,157));
    static readonly Pen stem = new(new SolidColorBrush(Color.FromRgb(83,111,93)), 1.5);
    static readonly Pen edge = new(new SolidColorBrush(Color.FromArgb(128,94,76,108)), 1.5);
    static readonly Pen ink = new(Brushes.Black, 3.5) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
    static readonly DrawingImage portrait = Portrait();

    static DrawingImage Portrait()
    {
        var drawing = new DrawingGroup();
        using (var d = drawing.Open())
        {
            d.DrawGeometry(Brushes.White, edge, body);
            d.PushClip(body);
            d.DrawGeometry(new LinearGradientBrush(Colors.White, Color.FromRgb(255,213,230), 60), null, pink);
            d.Pop();
            foreach (Point p in new Point[] { new(99,63), new(115,66), new(126,77), new(137,83), new(139,95), new(116,85) })
            {
                d.DrawLine(stem, new(89 + p.X % 8,142), p);
                d.PushTransform(new TranslateTransform(100 + (p.X-100)*.48, 103 + p.Y%6));
                d.PushTransform(new RotateTransform(p.X%2 == 0 ? 52 : -22));
                d.DrawGeometry(green,stem,leaf);
                d.Pop(); d.Pop();
            }
            foreach (Point p in new Point[] { new(99,63), new(114,65), new(125,74), new(138,79), new(141,91), new(118,84) })
            {
                d.PushTransform(new TranslateTransform(p.X,p.Y));
                for (int i=0;i<5;i++)
                {
                    d.PushTransform(new RotateTransform(i*72));
                    d.DrawEllipse(i%2==0 ? rose : petal,null,new(0,-6),5.4,6);
                    d.Pop();
                }
                d.DrawEllipse(Brushes.DarkSlateGray,null,new(),1.9,2);
                d.Pop();
            }
            d.DrawGeometry(Brushes.LavenderBlush,edge,arm);
        }
        var result = new DrawingImage(drawing);
        result.Freeze();
        return result;
    }

    readonly TranslateTransform position = new();
    readonly Stopwatch clock = Stopwatch.StartNew();
    int corner = Random.Shared.Next(4), mood = -1;
    double last, gestureStart, zoom = .54;
    bool enabled, dragging, placed;
    Point down;
    Vector grab, gaze;
    public Func<bool,bool,double> Inset { get; set; } = (_,_) => 16;
    public Func<bool,bool,double> ScaleForCorner { get; set; } = (_,_) => .54;

    public FlowerGhost()
    {
        Width = 84; Height = 90; Opacity = 0;
        Cursor = Cursors.Hand;
        RenderTransform = position;
        IsHitTestVisible = false;
        AutomationProperties.SetName(this,"Flower ghost");
        IsVisibleChanged += (_, _) => UpdateAnimation();
        LostMouseCapture += (_, _) => dragging = false;
    }

    void UpdateAnimation()
    {
        CompositionTarget.Rendering -= RenderGhost;
        if (IsVisible && (enabled || Opacity > 0))
        {
            last = clock.Elapsed.TotalSeconds;
            CompositionTarget.Rendering += RenderGhost;
        }
    }

    public void Fade(bool show)
    {
        enabled = IsHitTestVisible = show;
        if (!show && IsMouseCaptured) ReleaseMouseCapture();
        UpdateAnimation();
    }

    void RenderGhost(object? sender, EventArgs e)
    {
        if (Parent is not Canvas host || host.ActualWidth < 1 || host.ActualHeight < 1) return;
        double time = clock.Elapsed.TotalSeconds;
        double dt = Math.Min(.08,time-last);
        if (dt < .015) return;
        last = time;
        Opacity = Math.Clamp(Opacity + (enabled ? 1 : -1)*dt/.42, 0, 1);
        if (Opacity == 0 && !enabled) { placed = false; UpdateAnimation(); return; }
        bool right = (corner & 1) != 0, bottom = (corner & 2) != 0;
        double inset = Inset(right,bottom);
        // Keep the top-left navigation buttons reachable on short windows.
        if (!dragging) zoom += (ScaleForCorner(right,bottom)-zoom)*(placed ? 1-Math.Exp(-dt*14) : 1);
        double w = 154*zoom, h = 162*zoom;
        if (!dragging)
        {
            double x = right ? host.ActualWidth-w-15 : 15;
            double y = bottom ? host.ActualHeight-h-inset : inset;
            double ease = placed ? 1-Math.Exp(-dt*14) : 1;
            position.X += (x-position.X)*ease;
            position.Y += (Math.Clamp(y,8,Math.Max(8,host.ActualHeight-h-8))-position.Y)*ease;
            placed = true;
        }
        var v = Mouse.GetPosition(host) - new Point(position.X+68*zoom,position.Y+40*zoom);
        v /= Math.Max(48,v.Length);
        var old = gaze;
        gaze += (v-gaze)*(1-Math.Exp(-dt*16));
        if (time-gestureStart > 1.65 && mood >= 0) { mood = -1; InvalidateVisual(); }
        if ((gaze-old).Length > .0005 || mood >= 0 || Math.Abs(time-lastDraw) > .032)
        {
            lastDraw = time;
            InvalidateVisual();
        }
    }
    double lastDraw;

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        e.Handled = true;
        down = e.GetPosition((Canvas)Parent);
        grab = down - new Point(position.X,position.Y);
        CaptureMouse();
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (!IsMouseCaptured || Parent is not Canvas host) return;
        var p = e.GetPosition(host);
        if (!dragging && (p-down).Length < 5) return;
        dragging = true;
        position.X = Math.Clamp(p.X-grab.X,0,Math.Max(0,host.ActualWidth-154*zoom));
        position.Y = Math.Clamp(p.Y-grab.Y,0,Math.Max(0,host.ActualHeight-162*zoom));
        e.Handled = true;
    }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (!IsMouseCaptured || Parent is not Canvas host) return;
        e.Handled = true;
        if (dragging)
            corner = (position.X+77*zoom >= host.ActualWidth/2 ? 1 : 0) |
                     (position.Y+81*zoom >= host.ActualHeight/2 ? 2 : 0);
        else
        {
            mood = Random.Shared.Next(3);
            gestureStart = clock.Elapsed.TotalSeconds;
        }
        ReleaseMouseCapture();
    }

    protected override void OnRender(DrawingContext d)
    {
        double time = clock.Elapsed.TotalSeconds;
        double t = Math.Clamp((time-gestureStart)/1.65,0,1);
        double pulse = mood < 0 ? 0 : Math.Sin(Math.PI*t);
        d.PushTransform(new ScaleTransform(zoom,zoom));
        d.PushTransform(new TranslateTransform(0,8*Math.Sin(time*2.2)));
        double tilt = mood switch { 0 => -11, 1 => 12, 2 => 9*Math.Sin(30*t), _ => 0 };
        d.PushTransform(new RotateTransform(tilt*pulse + 2*Math.Sin(time*2),70,88));
        d.DrawImage(portrait,portrait.Drawing.Bounds);
        d.PushTransform(new TranslateTransform(gaze.X*7,gaze.Y*5));
        if (mood == 1 && pulse > .6) d.DrawGeometry(null,ink,happy);
        else foreach (double x in new[]{53d,85d})
        {
            double y = x < 60 ? 38 : 41;
            d.DrawEllipse(Brushes.Black,null,new(x,y),6.7,11.5);
            d.DrawEllipse(Brushes.White,null,new(x-1+gaze.X*3,y-4+gaze.Y*3),2,3);
        }
        double blush = mood == 1 ? pulse : .45*pulse;
        d.PushOpacity(.2+.75*blush);
        foreach (double x in new[]{44d,90d}) d.DrawEllipse(ruby,null,new(x,54),9+blush*3,5+blush*2);
        d.Pop();
        if (mood == 2 && pulse > .2) d.DrawGeometry(null,ink,brows);
        if (mood == 0 && pulse > .24) d.DrawGeometry(null,ink,kiss);
        else if (mood == 2) d.DrawGeometry(null,ink,pout);
        else d.DrawGeometry(Brushes.Black,null,smile);
        if (mood == 0)
        {
            d.PushOpacity(Math.Min(1,pulse*2));
            d.PushTransform(new TranslateTransform(68+Math.Sin(t*4)*24,54-81*t));
            d.PushTransform(new ScaleTransform(.5+t*1.5,.5+t*1.5));
            d.DrawGeometry(ruby,null,heart);
            d.Pop();d.Pop();d.Pop();
        }
        d.Pop(); d.Pop(); d.Pop(); d.Pop();
    }
}
