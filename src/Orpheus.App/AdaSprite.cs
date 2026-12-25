namespace Orpheus;

// The supplied GIF uses 10x10 source blocks. AdaWong.sprite holds the ten unique
// 40x84 poses at native pixel resolution, with the exterior flood-filled to '.'.
sealed class AdaSprite
{
    public const string Name = "Ada Wong";
    public const int Width = 68, Height = 96;
    const int W = 40, H = 84;
    static readonly int[] sequence = [0,1,2,3,4,5,6,7,8,1,9,3,4,5,6,7,0,1,2,3,4,5,6,7];
    static readonly int[] colors = Palette();
    static readonly int[][] frames = Load();
    readonly ScenePet owner;
    readonly int[] pixels = new int[Width * Height];
    readonly WriteableBitmap bitmap = new(Width, Height, 96, 96, PixelFormats.Bgra32, null);
    readonly DispatcherTimer timer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(80) };
    int tick, age, gaze;
    Reaction mood;

    static int[] Palette()
    {
        const string keys = "ra:#HNsgDoBbtwPzW+*~y!";
        int[] rgb = [0xa12f44,0x752035,0x5b1532,0x03041f,0x22233a,0x11122c,0xfacea2,
            0x263c53,0x420b31,0xe08b6c,0x33465e,0x0e1c59,0x57353b,0xad5d50,0x8f1979,
            0x40212f,0xf4f1df,0xff4478,0xff9ca8,0x69dfff,0xffda68,0xf64646];
        var result = new int[128];
        for (int i = 0; i < keys.Length; i++) result[keys[i]] = rgb[i] | unchecked((int)0xff000000);
        return result;
    }

    static int[][] Load()
    {
        using var reader = new StreamReader(Application.GetResourceStream(new Uri("pack://application:,,,/AdaWong.sprite"))!.Stream);
        return reader.ReadToEnd().Where(c => !char.IsWhiteSpace(c)).Select(c => colors[c]).Chunk(W * H).ToArray();
    }

    public AdaSprite(ScenePet owner)
    {
        this.owner = owner;
        RenderOptions.SetBitmapScalingMode(owner, BitmapScalingMode.NearestNeighbor);
        timer.Tick += (_, _) =>
        {
            if (!owner.IsVisible) { Stop(); return; }
            tick = (tick + 1) % sequence.Length;
            age = (age + 1) % 24;
            Paint();
        };
        Paint();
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

    void Stamp(int x, int y, params string[] lines)
    {
        for (int row = 0; row < lines.Length; row++)
            for (int col = 0; col < lines[row].Length; col++)
            {
                char c = lines[row][col];
                if (c != '.' && (uint)(x + col) < Width && (uint)(y + row) < Height)
                    pixels[(y + row) * Width + x + col] = colors[c];
            }
    }
    void Heart(int x, int y) => Stamp(x, y, ".##.##.", "#**#++#", "#*++++#", "#+++++#", ".#+++#.", "..#+#..", "...#...");
    void Spark(int x, int y) => Stamp(x, y, "..y..", "..y..", "yyWyy", "..y..", "..y..");
    void Paint()
    {
        Array.Clear(pixels);
        int pose = sequence[tick];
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
        int left = 14 + dx, top = 12 + dy;
        for (int row = 0; row < H && top + row < Height; row++)
            Array.Copy(frames[pose], row * W, pixels, (top + row) * Width + left, W);

        // Anchor all face details to the eye, which shifts one row as she steps.
        int x = left + 15, y = top + (pose is 1 or 2 or 3 or 4 or 9 ? 20 : 19);
        void Blush() => Stamp(x + 3, y + 3, "*+*+", ".*.*");
        void Closed() => Stamp(x, y - 1, "ssssss", "ssssss", "#ssss#", "s####s");
        void Smile() => Stamp(x + 1, y + 5, "w..w", ".ww.");
        switch (mood)
        {
            case Reaction.Kiss:
                Closed(); Blush();
                Stamp(x, y + 4, ".++", "++.", ".++");
                Heart(x - 9 - (timer.IsEnabled ? step * 2 : 10), y + 1 - (timer.IsEnabled ? step : 6));
                if (step > 5) Spark(x - 13, y - 4);
                break;
            case Reaction.Cute:
                Blush(); Smile();
                Stamp(x, y - 1, "s####s", "#WW###", "#WW###", "s###Ws");
                Spark(x - 12, y - 10 + hop);
                Spark(x + 23, y - 5 - hop);
                Heart(x + 13, y - 23 + hop);
                break;
            case Reaction.Love:
                Heart(x - 1, y - 3); Blush(); Smile();
                Heart(x - 13, y - 9 - step);
                Heart(x + 20, y - 13 - (step + 6) % 12);
                break;
            case Reaction.Angry:
                Stamp(x - 1, y - 3, "sssss##", "sss###.", "####...");
                Stamp(x + 1, y + 5, ".###", "#...");
                Stamp(x + 19, y - 17 - hop / 2, "..!!..!!..", "..!!..!!..", "!!!!..!!!!", "..........", "!!!!..!!!!", "..!!..!!..", "..!!..!!..");
                break;
            case Reaction.Sad:
                Closed();
                Stamp(x, y + 2 + step / 2, "~.", "W~", "~~");
                Stamp(x + 2, y + 5, ".ww.", "w..w");
                break;
            case Reaction.Shadow:
                Stamp(x - 12, y - 16 + hop / 2, "..~~~..", ".~~....", "~~.....", "~~.....", "~~~...~", ".~~~~~.", "..~~~..");
                Stamp(x, y, "W##W", "W##W");
                break;
            case Reaction.Scared:
                Stamp(x, y - 1, "s###s", "#WWW#", "#W#W#", "s###s");
                Stamp(x + 2, y + 5, "##", "##");
                Stamp(x + 18, y - 9 + step / 2, "..~.", ".~~.", ".W~~", "~~~~", ".~~.");
                break;
            case Reaction.Laughing:
                Stamp(x, y - 1, "ssssss", "s####s", "#ssss#", "ssssss");
                Stamp(x + 1, y + 4, "####", "w++w", ".ww.");
                Stamp(x - 11, y - 7 - hop, "y...y", ".y.y.", "..y..");
                break;
            case Reaction.Celebrating:
                for (int i = 0; i < 9; i++)
                {
                    int col = 4 + i * 7, row = (i * 13 + age * 2) % 48;
                    Stamp(col, row, i % 3 == 0 ? "++" : i % 3 == 1 ? "yy" : "~~");
                }
                Blush(); Smile(); Spark(x - 11, y - 8);
                break;
            case Reaction.Sleepy:
                Closed();
                Stamp(x - 9, y - 9, "WWWW", "..W.", ".W..", "WWWW");
                Stamp(x - 16, y - 16, "~~~~~", "...~.", "..~..", ".~...", "~~~~~");
                break;
            case Reaction.Startled:
                Stamp(x - 11, y - 14 - hop, "yyy", "yyy", "yyy", ".y.", ".y.", "...", ".y.");
                Stamp(x + 2, y + 4, "##", "##");
                break;
            case Reaction.Curious:
                Stamp(x - 11, y - 16 - hop / 2, ".~~~.", "~...~", "...~.", "..~..", "..~..", ".....", "..~..");
                break;
            case Reaction.Excited:
                Spark(x - 12, y - 13 + hop); Spark(x + 21, y - 11 - hop); Smile();
                break;
            default:
                if (gaze != 0 && pose < 8)
                    Stamp(x, y, gaze > 0 ? "WW##" : "##WW", gaze > 0 ? "WW##" : "##WW");
                break;
        }
        bitmap.WritePixels(new Int32Rect(0, 0, Width, Height), pixels, Width * 4, 0);
    }
}
