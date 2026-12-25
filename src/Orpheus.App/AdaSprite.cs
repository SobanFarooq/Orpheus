namespace Orpheus;

// The supplied GIF uses 10x10 source blocks. AdaWong.sprite holds the ten unique
// 40x84 poses at native pixel resolution, with the exterior flood-filled to '.'.
sealed class AdaSprite : PixelSprite
{
    public const string Name = "Ada Wong";
    const int W = 40, H = 84;
    static readonly int[] sequence = [0,1,2,3,4,5,6,7,8,1,9,3,4,5,6,7,0,1,2,3,4,5,6,7];
    static readonly int[][] frames = Load();

    public AdaSprite(ScenePet owner) : base(owner) => Paint();

    static int[][] Load()
    {
        var palette = Palette();
        using var reader = new StreamReader(Application.GetResourceStream(new Uri("pack://application:,,,/AdaWong.sprite"))!.Stream);
        return reader.ReadToEnd().Where(c => !char.IsWhiteSpace(c)).Select(c => palette[c]).Chunk(W * H).ToArray();
    }

    protected override void DrawCharacter(int dx, int dy, int step, int hop)
    {
        int pose = sequence[tick];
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
                Heart(x - 9 - (Moving ? step * 2 : 10), y + 1 - (Moving ? step : 6));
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
    }
}
