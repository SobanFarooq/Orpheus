namespace Orpheus;

public sealed class ScenePet : FrameworkElement
{
    readonly TranslateTransform bounce = new();
    string species = "";
    PixelSprite? sprite;
    Reaction mood;
    double gaze;
    int beat;
    bool blink;
    int phase;
    internal Reaction Mood => mood;
    public string Species
    {
        get => species;
        set
        {
            if (species == value) return;
            species = value;
            sprite?.Stop();
            sprite = PixelSprite.Create(value, this);
            if (sprite != null)
            {
                bounce.BeginAnimation(TranslateTransform.XProperty, null);
                bounce.BeginAnimation(TranslateTransform.YProperty, null);
            }
            InvalidateVisual();
        }
    }

    public ScenePet()
    {
        Width = Height = 98;
        RenderTransform = bounce;
        IsHitTestVisible = false;
        IsVisibleChanged += (_, _) => { if (!IsVisible) sprite?.Stop(); };
        Unloaded += (_, _) => sprite?.Stop();
    }

    public void React(Reaction next, double focus, bool motion)
    {
        if (sprite != null)
        {
            mood = next;
            sprite.React(next, focus, motion && IsVisible);
            return;
        }
        bool changed = mood != next;
        phase = motion && !changed ? (phase + 1) % 8 : 0;
        if (!motion || changed)
        {
            bounce.BeginAnimation(TranslateTransform.XProperty, null);
            bounce.BeginAnimation(TranslateTransform.YProperty, null);
        }
        if (motion && changed && next is Reaction.Angry or Reaction.Scared)
        {
            double amount = next == Reaction.Angry ? 3 : 1.6;
            bounce.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-amount, amount,
                TimeSpan.FromMilliseconds(next == Reaction.Angry ? 78 : 54))
                { AutoReverse = true, RepeatBehavior = new RepeatBehavior(5), FillBehavior = FillBehavior.Stop });
        }
        if (motion && phase % 4 == 0 && next is Reaction.Love or Reaction.Kiss or Reaction.Cute or Reaction.Laughing or Reaction.Celebrating)
        {
            bounce.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, next == Reaction.Celebrating ? -14 : -5,
                TimeSpan.FromMilliseconds(next == Reaction.Laughing ? 115 : 245))
                { AutoReverse = true, RepeatBehavior = new RepeatBehavior(next == Reaction.Laughing ? 3 : 1),
                  EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } });
        }
        else if (motion && ((next == Reaction.Startled && changed) || (next == Reaction.Excited && beat % 3 == 0)))
        {
            bounce.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, next == Reaction.Startled ? -12 : -5,
                TimeSpan.FromMilliseconds(145)) { AutoReverse = true, EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } });
        }
        mood = next;
        gaze = motion ? Math.Clamp(focus * 5, -2.5, 2.5) : 0;
        blink = motion && ++beat % 19 == 0;
        InvalidateVisual();
    }

    static Brush Paint(uint rgb)
    {
        var brush = new SolidColorBrush(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
        brush.Freeze();
        return brush;
    }
    static readonly Brush Ink = Paint(0x352333), Cream = Paint(0xFFF3D8), Rose = Paint(0xFF9498),
        Ginger = Paint(0xF8A952), Caramel = Paint(0xD48754), Cocoa = Paint(0x854732), Lilac = Paint(0xE9DDFB),
        Mint = Paint(0x52D1B7), Gold = Paint(0xFFD05C), Pink = Paint(0xFF4077), Tear = Paint(0x79DFFF);
    static readonly Pen Edge = new(Ink, 2.3) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };

    protected override void OnRender(DrawingContext dc)
    {
        if (sprite != null) { sprite.Draw(dc); return; }
        bool cat = species.StartsWith("Miso"), dog = species.StartsWith("Pip");
        bool asleep = mood == Reaction.Sleepy, shock = mood == Reaction.Startled, happy = mood is Reaction.Excited or Reaction.Laughing or Reaction.Celebrating;
        bool love = mood is Reaction.Love or Reaction.Kiss, angry = mood == Reaction.Angry, sad = mood == Reaction.Sad, scared = mood == Reaction.Scared;
        Brush fur = cat ? Ginger : dog ? Caramel : Lilac;
        void Oval(Brush fill, double x, double y, double w, double h, bool line = false) =>
            dc.DrawEllipse(fill, line ? Edge : null, new(x, y), w, h);
        void Path(Brush? fill, string geometry) => dc.DrawGeometry(fill, Edge, Geometry.Parse(geometry));
        void Heart(double x, double y, double size)
        {
            dc.PushTransform(new TranslateTransform(x, y));
            dc.PushTransform(new ScaleTransform(size, size));
            Path(Pink, "M0,7 C-16,-3 -5,-11 0,-5 C5,-11 16,-3 0,7 Z");
            Oval(Brushes.White, -4, -3, 1.3, 1.5);
            dc.Pop(); dc.Pop();
        }
        dc.PushTransform(new ScaleTransform(ActualWidth / 100, ActualHeight / 100));
        Oval(new SolidColorBrush(Color.FromArgb(110, 0, 0, 0)), 50, 92, 44, 5);
        dc.PushTransform(new RotateTransform(happy ? beat % 2 == 0 ? 16 : -12 : 0, 70, 82));
        if (cat) Path(Ginger, "M65,86 C88,94 98,66 89,61 C78,57 88,78 68,75 Z");
        else Oval(dog ? Cocoa : Cream, 75, 79, 12, 11, true);
        dc.Pop();
        Oval(fur, 48, 72, 25, 21, true);
        Oval(Cream, 48, 76, 16, 15);
        Oval(Cream, 31, 88, 11, 6, true);
        Oval(Cream, 65, 88, 11, 6, true);
        dc.DrawRoundedRectangle(Mint, Edge, new Rect(26, 59, 44, 10), 5, 5);
        Oval(Gold, 48, 70, 5, 5, true);
        dc.PushTransform(new RotateTransform(mood == Reaction.Curious ? -12 : asleep || sad ? 8 : love ? -7 : gaze * 2, 48, 54));
        dc.PushTransform(new TranslateTransform(0, asleep || sad ? 5 : shock ? -4 : scared ? 3 : 0));
        foreach (int side in new[] { -1, 1 })
        {
            dc.PushTransform(new ScaleTransform(side, 1, 48, 0));
            if (cat)
            {
                Path(fur, "M58,29 Q78,5 79,19 L79,45 Z");
                Oval(Rose, 73, 30, 3, 7);
            }
            else if (dog) Oval(Cocoa, 76, 40, 13, 19, true);
            else
            {
                dc.PushTransform(new RotateTransform(asleep ? 53 : 15, 62, 34));
                Oval(fur, 62, 21, 9, 19, true);
                Oval(Rose, 62, 21, 4, 13);
                dc.Pop();
            }
            dc.Pop();
        }
        Oval(fur, 48, 45, 32, 22, true);
        if (cat)
        {
            Oval(Caramel, 48, 29, 3, 5);
            Oval(Caramel, 40, 29, 2, 4);
            Oval(Caramel, 56, 29, 2, 4);
        }
        if (dog) Oval(Cream, 48, 43, 8, 19);
        Oval(Cream, 48, 54, 14, 10);
        foreach (int side in new[] { -1, 1 })
        {
            double x = 48 + 14 * side;
            Oval(Rose, 48 + 21 * side, 52, 5, 2.7);
            if (angry || sad || scared)
            {
                double slope = angry ? 3 : -2;
                dc.DrawLine(Edge, new(x - 5 * side, 36 + slope), new(x + 6 * side, 36 - slope));
            }
            if (mood == Reaction.Cute) Oval(Rose, x + side * 6, 52, 7, 4);
            if (love) Heart(x, 44, .86 + .04 * (phase % 3));
            else if (asleep || blink || happy)
            {
                dc.DrawLine(Edge, new(x - 4, 44), new(x, happy ? 41 : 46));
                dc.DrawLine(Edge, new(x, happy ? 41 : 46), new(x + 4, 44));
            }
            else
            {
                double r = shock || scared ? 7 : mood == Reaction.Shadow || sad ? 6 : angry ? 3.6 : 4.6;
                Oval(Ink, x + gaze, 44, r, r + 1);
                Oval(Brushes.White, x + gaze - 1.4, 42, 1.85, 1.85);
                Oval(Brushes.White, x + gaze + 1.6, 46, .85, .85);
            }
            if (sad || mood == Reaction.Laughing)
                Oval(Tear, x + side * 3, (sad ? 51 : 47) + (phase % 4) * 2, 2.2, 3.3);
            if (cat) for (int i = 0; i < 2; i++)
                dc.DrawLine(Edge, new(48 + 27 * side, 51 + 4 * i), new(48 + 36 * side, 49 + 8 * i));
        }
        Oval(dog ? Ink : Rose, 48, 50, dog ? 4 : 2.8, 2);
        if (mood == Reaction.Kiss) Path(Pink, "M45,54 L50,55 48,57 51,59 45,60 43,57 Z");
        else if (angry) Path(Cream, "M40,59 Q48,50 56,59 L54,62 L42,62 Z");
        else if (sad || scared) Path(null, "M43,59 Q48,53 53,59");
        else if (shock) Oval(Ink, 48, 57, 3, 4);
        else
        {
            if (happy) Oval(Rose, 48, 58, 4, 5, true);
            Path(null, "M41,54 Q44,59 48,53 Q52,59 55,54");
        }
        dc.Pop(); dc.Pop();
        if (shock || scared || angry || mood == Reaction.Shadow)
        {
            Oval(Cream, 29, 63, 7, 8, true);
            Oval(Cream, 67, 63, 7, 8, true);
        }
        if (mood == Reaction.Kiss) Heart(41 - phase * 5, 57 - phase * 3, .55 + phase * .09);
        if (mood == Reaction.Cute)
        {
            Heart(82, 17 - phase, .7);
            Path(Gold, "M12,8 L14,15 20,17 14,19 12,26 10,19 4,17 10,15 Z");
        }
        if (love)
        {
            Heart(87 + Math.Sin(phase), 23 - phase * 3, .92 - phase * .045);
            Heart(12, 23 - (phase + 4) % 8 * 3, .61);
        }
        if (angry)
        {
            dc.PushTransform(new RotateTransform(phase % 2 == 0 ? 8 : -8, 85, 17));
            Path(Pink, "M84,4 L89,4 Q87,14 97,12 L97,17 Q87,15 90,26 L85,26 Q86,16 76,19 L76,14 Q86,15 84,4 Z");
            dc.Pop();
        }
        if (scared) Path(Tear, "M87,12 C84,19 76,28 87,29 C98,28 90,19 87,12 Z");
        if (mood == Reaction.Celebrating)
        {
            for (int i = 0; i < 8; i++)
            {
                double x = 7 + 12 * i, y = (phase * 4 + i * 13) % 27;
                dc.PushTransform(new RotateTransform(i * 36 + phase * 15, x, y));
                dc.DrawRectangle((i % 3) switch { 0 => Pink, 1 => Gold, _ => Mint }, null, new Rect(x - 2, y - 3, 4, 7));
                dc.Pop();
            }
        }
        if (shock) Path(Gold, "M84,9 L92,11 87,24 83,23 Z M82,28 L87,29 86,34 81,33 Z");
        if (asleep) Path(null, "M80,15 L89,15 80,24 89,24");
        dc.Pop();
    }
}
