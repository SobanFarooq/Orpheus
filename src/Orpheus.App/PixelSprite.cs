namespace Orpheus;

abstract class PixelSprite
{
    public static bool Supports(string name) => name is AdaSprite.Name or LeonSprite.Name;
    public static PixelSprite? Create(string name, ScenePet owner) => name switch
    {
        AdaSprite.Name => new AdaSprite(owner),
        LeonSprite.Name => new LeonSprite(owner),
        _ => null
    };

    public const int Width = 68, Height = 96;
    static readonly int[] common = Palette();
    protected virtual int[] Colors => common;
    readonly ScenePet owner;
    protected readonly int[] pixels = new int[Width * Height];
    readonly WriteableBitmap bitmap = new(Width, Height, 96, 96, PixelFormats.Bgra32, null);
    readonly DispatcherTimer timer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(80) };
    protected int tick, age, gaze;
    protected bool Moving => timer.IsEnabled;
    protected Reaction mood;

    protected static int[] Palette()
    {
        const string keys = "ra:#HNsgDoBbtwPzW+*~y!";
        int[] rgb = [0xa12f44,0x752035,0x5b1532,0x03041f,0x22233a,0x11122c,0xfacea2,
            0x263c53,0x420b31,0xe08b6c,0x33465e,0x0e1c59,0x57353b,0xad5d50,0x8f1979,
            0x40212f,0xf4f1df,0xff4478,0xff9ca8,0x69dfff,0xffda68,0xf64646];
        var result = new int[128];
        for (int i = 0; i < keys.Length; i++) result[keys[i]] = rgb[i] | unchecked((int)0xff000000);
        return result;
    }

    protected PixelSprite(ScenePet owner)
    {
        this.owner = owner;
        RenderOptions.SetBitmapScalingMode(owner, BitmapScalingMode.NearestNeighbor);
        timer.Tick += (_, _) =>
        {
            if (!owner.IsVisible) { Stop(); return; }
            tick = (tick + 1) % 24;
            age = (age + 1) % 24;
            Paint();
        };
    }

    public void Stop() => timer.Stop();

    public void React(Reaction next, double focus, bool motion)
    {
        if (next != mood) age = 0;
        mood = next;
        gaze = motion ? Math.Sign(focus) : 0;
        if (motion && next != Reaction.Sleepy) timer.Start();
        else { Stop(); tick = age = 0; }
        Paint();
    }

    public void Draw(DrawingContext dc)
    {
        double scale = Math.Min(owner.ActualWidth / Width, owner.ActualHeight / Height);
        dc.DrawImage(bitmap, new Rect((owner.ActualWidth - Width * scale) / 2,
            owner.ActualHeight - Height * scale, Width * scale, Height * scale));
    }

    protected void Stamp(int x, int y, params string[] lines)
    {
        for (int row = 0; row < lines.Length; row++)
            for (int col = 0; col < lines[row].Length; col++)
            {
                char c = lines[row][col];
                if (c != '.' && (uint)(x + col) < Width && (uint)(y + row) < Height)
                    pixels[(y + row) * Width + x + col] = Colors[c];
            }
    }
    protected void Heart(int x, int y) => Stamp(x, y, ".##.##.", "#**#++#", "#*++++#", "#+++++#", ".#+++#.", "..#+#..", "...#...");
    protected void Spark(int x, int y) => Stamp(x, y, "..y..", "..y..", "yyWyy", "..y..", "..y..");
    protected void Paint()
    {
        Array.Clear(pixels);
        int step = age % 12, hop = Math.Max(0, 4 - Math.Abs(4 - step));
        int dx = mood switch
        {
            Reaction.Angry when step < 6 => step % 2 == 0 ? -2 : 2,
            Reaction.Scared => step % 2 == 0 ? 1 : -1,
            Reaction.Kiss => -hop / 2,
            _ => 0
        };
        int dy = mood switch
        {
            Reaction.Celebrating => -hop * 2,
            Reaction.Startled when age < 8 => -hop * 2,
            Reaction.Laughing => -(age % 4 == 1 ? 3 : 0),
            Reaction.Excited => -hop,
            Reaction.Sad or Reaction.Sleepy => 2,
            _ => 0
        };
        DrawCharacter(dx, dy, step, hop);
        bitmap.WritePixels(new Int32Rect(0, 0, Width, Height), pixels, Width * 4, 0);
    }

    protected abstract void DrawCharacter(int dx, int dy, int step, int hop);
}
