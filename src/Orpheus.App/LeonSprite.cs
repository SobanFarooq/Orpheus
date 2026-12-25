namespace Orpheus;

// Separate layers keep the boots planted while the shoulders and head move.
sealed class LeonSprite : PixelSprite
{
    public const string Name = "Leon Kennedy";
    static readonly int[] palette = LeonPalette();
    protected override int[] Colors => palette;
    public LeonSprite(ScenePet owner) : base(owner) => Paint();

    static int[] LeonPalette()
    {
        var p = Palette();
        const string keys = "1234567890ABCDEFGJKL";
        int[] shades = [
            0x43242a, 0x704243, 0x905b50, 0xb07c60, 0xd29e75, 0xf3c993, // hair
            0x22243d, 0x343a58, 0x4e5d80, 0x8495b7, // uniform
            0x271e2b, 0x593831, 0x9a6249, 0xe7ad74, // leather and fittings
            0xffe4c7, 0xf3b49e, 0xbe7161, 0x599aba, 0xd2ecff, 0x121326
        ];
        for (int i = 0; i < shades.Length; i++) p[keys[i]] = shades[i] | unchecked((int)0xff000000);
        return p;
    }

    protected override void DrawCharacter(int dx, int dy, int step, int hop)
    {
        int breath = tick is >= 5 and <= 13 ? 1 : 0;
        bool low = mood is Reaction.Sleepy or Reaction.Sad;
        int x = dx, y = low ? 0 : dy;
        Legs(x, y);
        int shoulders = y + breath + (low ? 2 : 0);
        Uniform(x, shoulders);
        int lean = mood == Reaction.Curious ? -2 : mood == Reaction.Scared ? 1 : 0;
        int headX = x + lean + (mood == Reaction.Watching ? gaze : 0);
        int headY = shoulders + (low ? 2 : mood == Reaction.Cute ? hop / 2 : 0);
        Head(headX, headY);
        int lift = mood == Reaction.Angry ? -2 : low ? 2 : 0;
        Arms(x, shoulders + lift);
        Expression(headX, headY, step, hop);
    }

    void Legs(int x, int y)
    {
        Stamp(15+x, 62+y,
            "........#77888877778888888777#",
            ".......#889998887778889999887#",
            ".......#8999998877778889999877#",
            "......#88999988777#77888999877#",
            ".....#87778888777###7778887777#",
            ".....#BAAA777777#...#777AAABBA#",
            "....#8BABBAAAAA#.....#AAAABBBA#",
            "....#990988877#......#778899987#",
            "...#899988877#.......#778899987#",
            "...#88887777#........#777888887#",
            "...#77777777#.........#77777777#",
            "..#77777777#..........#7777AAA7#",
            "..#AAAABAAA#..........#AAABBBBA#",
            "..#ABBBBAAA#..........#ABBCCBBA#",
            "..#ABCBBBAA#..........#ABBBBAAA#",
            "..#ABBBBAA#...........#AAAAAAAA#",
            ".#AABBAAA#............#AABBBAAA#",
            ".#AAAAAAA#............#AABBBBAA#",
            ".#7800877#............#77880887#",
            ".#7788777#............#77788777#",
            ".#AAAAAAA#............#AAAAAAAA#",
            ".#AABBBBA#............#AABBCBBA#",
            "#AABBBBBBA#...........#AABBCCBBA#",
            "#AAAABBBBA#...........#AAAABBBBA#",
            "#AABBBAAAA#...........#ABBBBAAAA#",
            "#ABCCBBAAA#...........#AABBCCBBA#",
            "#BBBAAAAAA#...........#AAAABBBAA#",
            "###########...........###########");
        Stamp(10+x, 88+y, "....##AABBBBAAA#","..##ABBCCBBBAAA#",".#ABCCBBBAAAAAA#",
            "#AAAAAAAALLLLLL#","#LLLLLLLLLLLLLL#","################");
        Stamp(37+x, 88+y, "#AABBBAAA##", "#AABBCCBBBA##","#AAABBBCBBBBA#",
            "#LLLLLAAAAAAAA#","#LLLLLLLLLLLLL#","###############");
    }

    void Uniform(int x, int y)
    {
        Stamp(15+x, 38+y,
            "...........###########",
            "..........#GGFFFFEEFFG#",
            ".......####7GGFFFFFGG7####",
            ".....##89AB#77GFFFG77#BA98##",
            "....#8999ACB8877F7788BCA9988#",
            "...#89990ACBA9887899ABCA99988#",
            "..#899990ABBA9987899ABCA999988#",
            "..#899998ABBA9997899ABBA999988#",
            "..#889988ABBA9997899ABBA999887#",
            "..#777777ABBA8897898ABBA777777#",
            "..#887777A77A9887888A77A788877#",
            "...#AAA##A00A9987888A00A#AAAA#",
            "....#F#78ABBA8899888ABBA78#F#",
            "......#78ABCBA88888ABCBA87#",
            "......#778ABCB7777ABCBA877#",
            ".......#778ABCA77ACBA88777#",
            ".......#7778ABA88ABA88777#",
            ".......#78887778888887777#",
            ".......#77777787777777777#",
            "......##AAAAAAAAAAAAAAAAA##",
            "......#BCBAAABBB0000BBBAABA#",
            "......#BBBBAABBB0770BBBAABA#",
            "......#ABBAAAAAA0000AAAAAAA#",
            "......#AAA#77777777777#AAA#",
            ".......###.............###");
    }

    void Arms(int x, int y)
    {
        // Bent forearms and fingerless gloves around the diagonal barrel.
        Stamp(14+x, 49+y,
            "....###...................#####",
            "...#GFF#.................#GFFFE#",
            "..#GFFE#.................#GFFEE#",
            "..#GFFE#.................#GFFEEE#",
            "..#GFFF#.................#GFFEEE#",
            ".#GFFFE#.................#GFFEEE#",
            ".#GFFFE#................#GFFFEE#",
            ".#GFFFE#.............###GFFEEE#",
            ".#GFFFE#............#LLLGFFEE#",
            ".#GGFFE#...........#L788LGFF#",
            "..#GGFF#...........#L7877LG#",
            "....................#LLLLL#");
        for(int i=0;i<32;i++)
        {
            int rise = i / 2;
            Stamp(7+x+i, 65+y-rise, "#","0","8","7","L","#");
        }
        Stamp(6+x,65+y, ".##.", "#78#", "#L7#", "#77#", "#LL#", ".##.");
        Stamp(30+x,51+y,
            "........#######",
            "......##889988#",
            "....##8898877#",
            "..##88988777#",
            "##88988777##",
            "78877777##",
            "7777777#",
            "LL###77#",
            "##..#77#",
            "....#LL#",
            ".....##");
        Stamp(12+x,58+y,
            ".........#######",
            ".......##CBBCBB#",
            ".....##CBBCBBBA#",
            "...##CCBCBBBAA#",
            ".##BCCBBBAA##",
            "#ABBBBBAA##",
            ".#AAAAA##",
            "..#####");
        Stamp(16+x,59+y,
            "..#FF#FF#F#",".#EEFFEFFE#","#7GFFGFFGG#","#78BGBGBA#",
            ".#77877A#","..#7LLL#","...####");
        Stamp(33+x,54+y,
            "..#####", ".#88777#", "#77877LL#", "#FF#FF#LL#","#EEFFEFFL#",
            ".#GGFGG7#","..######");
    }

    void Head(int x, int y)
    {
        Stamp(16+x, 12+y,
            "............##########",
            ".........###3444554431####",
            ".......##34555665443223443##",
            "......#345566665443234555543#",
            ".....#34556666544324566665543#",
            "....#3455665544433455666555543#",
            "...#344555554443445555555544433#",
            "..#3344555444313455555554443332#",
            "..#3344444433134555555444333432#",
            ".#23333444321345555444443344332#",
            ".#23333343213455544443334444332#",
            "#223333342134554444333444434322#",
            "#223233321345544433334444334322#",
            "#123233213454443333444433343322#",
            "#122233213444333344443233343221#",
            "#122232134433334443322334332221#",
            "#122232134333444332133443322221#",
            "#112221343334433211344433222211#",
            ".#12221333443211FF1233211GG1221#",
            ".#11212344321FEEEEF111GFFEFG111#",
            ".#112134321FEEEEEEEEEEFGGEFG11#",
            "..#1213321FEEEEEEEEEEEEFGFFG11#",
            "..#111321FEEEEEEEEEEEEEFFFG11#",
            "...#1121FEEEEEEEEEEEEFFFGG11#",
            "...#111GEEEEEEEEEEEEFFGG111#",
            "....#1#GEEEEEEEEEEEFFGG111#",
            "......#GFEEEEEEEEEFFGG111#",
            ".......#GFFEEEEEEFFGG#111#",
            "........##GFFFFFFGG##.#1#",
            "..........##GGGGG##....#",
            "............#####");
    }
    void Expression(int x, int y, int step, int hop)
    {
        bool smile = mood is Reaction.Excited or Reaction.Love or Reaction.Cute or Reaction.Celebrating;
        bool shut = mood is Reaction.Sleepy or Reaction.Sad or Reaction.Kiss or Reaction.Laughing;
        if (shut || (tick == 17 && mood == Reaction.Watching))
        {
            Stamp(23+x,31+y, "FEEE","1EE1","E11E");
            Stamp(30+x,31+y, "EEEEE","1EEE1","E111E");
        }
        else
        {
            Stamp(23+x,30+y, ".111","1###","JKWE","J7WE","FEEE");
            Stamp(30+x,30+y, "11111","#####", gaze > 0 ? "WW7JK" : "K7JWW",
                gaze > 0 ? "WW7JE" : "E7JWW", "FEFEE");
        }
        // The long off-centre fringe overlaps the far eye and moves with the head.
        Stamp(21+x, 23+y,
            "....14454443", "...13454432", "...1344432", "..13444321", "..1344321",
            "..134321", ".123321", ".12321", ".1221", ".121", ".11", ".1");
        Stamp(36+x, 21+y,
            ".....54", "....543", "...5443", "..54432", ".54432", ".44321",
            "44321", "4321", "321", "21", "1");
        if (smile) Stamp(26+x,36+y,"G..G",".GG.");
        else Stamp(27+x,37+y,"GG");
        if (smile || mood == Reaction.Kiss)
        {
            Stamp(23+x,35+y,"*+*");
            Stamp(32+x,35+y,"*+*");
        }
        switch (mood)
        {
            case Reaction.Love:
                Heart(29+x,29+y); Heart(10+x,20+y-step); Heart(47+x,15+y-(step+6)%12);
                break;
            case Reaction.Kiss:
                Stamp(25+x,36+y,"E++EE","++EEE","E++EE");
                int flight = Moving ? step : 6;
                Heart(18+x-flight,33+y-flight);
                if (step >= 6) Spark(17+x,29+y);
                break;
            case Reaction.Cute:
                Stamp(30+x,30+y,".###.","#K#K#","#JJ7#","#77K#",".###.");
                Heart(42+x,7+y+hop); Spark(11+x,23+y-hop); Spark(50+x,33+y+hop);
                break;
            case Reaction.Sad:
                Stamp(26+x,36+y,".GG.","GEEG");
                Stamp(31+x,33+y+step/2, ".~.","KW~","~~.");
                Stamp(23+x,33+y+(step+4)%10/2,"~","K","~");
                break;
            case Reaction.Scared:
                Stamp(30+x,30+y,".###.","#WWW#","#W#W#","#WWW#",".###.");
                Stamp(27+x,36+y,"##","##");
                Stamp(44+x,23+y+step/2,"..~.",".~~.",".K~~","~~~~",".~~.");
                break;
            case Reaction.Laughing:
                Stamp(26+x,36+y,"####","G++G",".GG.");
                Stamp(9+x,24+y-hop,"y...y",".y.y.","..y.."); break;
            case Reaction.Angry:
                Stamp(29+x,28+y,"....11","..111.","111...");
                Stamp(22+x,28+y,"11...","111..","..111");
                Stamp(26+x,36+y,".111.","1EEE1");
                Stamp(43+x,12+y-hop/2,"..!!..!!..","..!!..!!..","!!!!..!!!!","..........","!!!!..!!!!","..!!..!!..","..!!..!!..");
                break;
            case Reaction.Sleepy:
                Stamp(13+x,20+y,"WWWW","..W.",".W..","WWWW");
                Stamp(6+x,12+y,"~~~~~","...~.","..~..",".~...","~~~~~"); break;
            case Reaction.Startled:
                Stamp(9+x,15+y-hop,"yyy","yyy","yyy",".y.",".y.","...",".y.");
                Stamp(27+x,36+y,"##","##"); break;
            case Reaction.Shadow:
                Stamp(9+x,14+y+hop/2,"..~~~..",".~~....","~~.....","~~.....","~~~...~",".~~~~~.","..~~~.."); break;
            case Reaction.Excited:
                Spark(10+x,18+y+hop); Spark(49+x,23+y-hop); break;
            case Reaction.Curious:
                Stamp(11+x,17+y-hop,".~~~.","~...~","...~.","..~..","..~..",".....","..~.."); break;
            case Reaction.Celebrating:
                for(int i=0;i<9;i++) Stamp(4+i*7,(i*13+age*2)%48,i%3==0 ? "++" : i%3==1 ? "yy" : "~~");
                Spark(48+x,24+y); break;
        }
    }
}
