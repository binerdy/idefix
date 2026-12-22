namespace Idefix.Core.Mascot;

public static class PixelTerrier
{
    private const int Top = 5;
    private const int Bottom = 3;
    private const int Side = 4;
    private const int HeadRows = 17;
    private const int LegRow = 20;
    private const int FrontSplit = 13;
    private const int BodyColumns = 21;
    private const int EyeRow = 8;
    private const int TailRow = 15;
    private const int TailColumn = 19;
    private const int PageColumn = 9;
    private const int PageRow = 13;
    private const int DirtPieces = 18;

    private const double DigStart = 0.9;
    private const double FindStart = 2.0;
    private const double JumpStart = 2.5;
    private const double TrotStart = 3.7;
    private const double BuryStart = 6.4;
    private const double RestStart = 7.2;
    private const double HopSeconds = 0.6;
    private const double StepSeconds = 0.16;

    private static readonly string[] Dog =
    [
        "...K................K.....",
        "..KWK..............KWK....",
        "..KWSK............KSWK....",
        ".KWSSWK.KK....KK.KWSSWK...",
        ".KWSSWWKWWKKKKWWKWWSSWK...",
        "KWWWWWWWWWWWWWWWWWWWWWWK..",
        "KWWWWWWWWWWWWWWWWWWWWWWK..",
        "KWWWGGGWWWWWWWWWWGGGWWWK..",
        "KWWWWEOWWWWWWWWWWOEWWWWK..",
        "KWWWWEEWWWWWWWWWWEEWWWWK..",
        "KWWWWWWWWWSSSSWWWWWWWWWK..",
        "KWWWWWWWWSSNNSSWWWWWWWWK..",
        "WKWWWWWWWWSNNSWWWWWWWWKW..",
        "KWWWWWWWWWWKKWWWWWWWWWWK..",
        ".KWWWWWWWWWPPWWWWWWWWWK...",
        "..WKWWWWWWWWWWWWWWWWKW....",
        "...KWKWWWWWWWWWWWWKWK.....",
        ".....KRRRRRYYRRRRRK.......",
        "....KWWWWWWWWWWWWWWK......",
        "...KWWWWWWWWWWWWWWWWK.....",
        "...KSWWWWWWWWWWWWWWS......",
        "...KSWWWKWWWWWWKWWWSK.....",
        "...KSWWWKWWWWWWKWWWSK.....",
        "..KWWWWWKWWWWWWKWWWWWK....",
        "..KKKKKKK.KKKK.KKKKKKK....",
    ];

    private static readonly string[][] Tail =
    [
        [
            "...K...",
            "...KK..",
            "..KWK..",
            "..WK...",
            ".KWK...",
            ".KK....",
        ],
        [
            ".......",
            "....K..",
            "...KWK.",
            "..KWK..",
            ".KWK...",
            ".KK....",
        ],
        [
            ".......",
            ".......",
            ".....K.",
            "...KWK.",
            ".KWWK..",
            ".KKK...",
        ],
    ];

    private static readonly string[] Page =
    [
        "GGGGG..",
        "GQQQQGG",
        "GQLLLQG",
        "GQQQQQG",
        "GQLLLQG",
        "GQLLQQG",
        "GGGGGGG",
    ];

    private enum Legs
    {
        Down,
        LeftUp,
        RightUp,
    }

    public static double Cycle => 8.0;

    public static int Width => Dog[0].Length;

    public static int Height => Dog.Length;

    public static int CanvasWidth => Width + (2 * Side);

    public static int CanvasHeight => Height + Top + Bottom;

    public static char[][] Compose(double seconds)
    {
        var t = seconds % Cycle;
        var canvas = Enumerable.Range(0, CanvasHeight).Select(_ => Enumerable.Repeat('.', CanvasWidth).ToArray()).ToArray();
        var pose = PoseAt(t);

        DrawShadow(canvas, pose.Lift);
        DrawDog(canvas, pose);
        if (pose.PaperRow is { } row)
        {
            Stamp(canvas, Page[..Math.Clamp(Height - row, 0, Page.Length)], row, PageColumn + pose.HeadShift);
        }

        if (t is (>= DigStart and < FindStart) or (>= BuryStart and < RestStart))
        {
            DrawDirt(canvas, t);
        }

        if (t is >= FindStart and < TrotStart)
        {
            DrawSparkles(canvas, t);
        }

        return canvas;
    }

    private static Pose PoseAt(double t)
    {
        var step = (int)(t / StepSeconds);
        var stepping = step % 2 == 0 ? Legs.LeftUp : Legs.RightUp;
        var blink = t % 2.7 is > 2.3 and < 2.42;
        var calmTail = Wag(t, 0.16);
        var happyTail = Wag(t, 0.07);

        return t switch
        {
            < DigStart => new Pose(Ease(t, 0.15, 0.3, 3), Sway(t, 0.45), 0, Legs.Down, calmTail, EyesClosed: false, PaperRow: null),
            < FindStart => new Pose(2 + (step % 2), step % 2 == 0 ? -1 : 1, 0, stepping, happyTail, EyesClosed: false, PaperRow: null),
            < JumpStart => new Pose(3 - Ease(t, FindStart + 0.2, 0.3, 3), 0, 0, Legs.Down, happyTail, EyesClosed: false, Rise(t)),
            < TrotStart => Hop(t - JumpStart, happyTail),
            < BuryStart => Trot(step, stepping, happyTail, blink),
            < RestStart => new Pose(1 + (step % 2), 0, 0, stepping, calmTail, EyesClosed: false, PageRow + Ease(t, BuryStart, 0.7, Height - PageRow)),
            _ => new Pose(0, 0, 0, Legs.Down, calmTail, t % 0.8 is > 0.35 and < 0.47, PaperRow: null),
        };
    }

    private static Pose Trot(int step, Legs legs, int tail, bool blink)
    {
        var lift = step % 2;
        var stride = step / 2;
        return new Pose(0, (stride % 4) switch { 1 => 1, 3 => -1, _ => 0 }, lift, legs, tail, blink, PageRow - lift);
    }

    private static Pose Hop(double sinceJump, int tail)
    {
        var hops = sinceJump / HopSeconds;
        var phase = hops - Math.Floor(hops);
        var lift = (int)Math.Round(4 * 4 * phase * (1 - phase));
        var crouch = lift == 0 ? 1 : 0;
        return new Pose(crouch, 0, lift, Legs.Down, tail, lift > 1, PageRow + crouch - lift);
    }

    private static int Rise(double t) => Height - Ease(t, FindStart, 0.45, Height - PageRow);

    private static int Ease(double t, double start, double duration, int distance)
    {
        var x = Math.Clamp((t - start) / duration, 0, 1);
        return (int)Math.Round(distance * x * x * (3 - (2 * x)));
    }

    private static int Sway(double t, double period) => (int)Math.Round(Math.Sin(2 * Math.PI * t / period));

    private static int Wag(double t, double frameSeconds) => ((int)(t / frameSeconds) % 4) switch { 0 => 0, 2 => 2, _ => 1 };

    private static void DrawDog(char[][] canvas, Pose pose)
    {
        Stamp(canvas, Tail[pose.TailFrame], TailRow - pose.Lift, TailColumn);
        for (var row = HeadRows; row < Height; row++)
        {
            for (var column = 0; column < Width; column++)
            {
                Put(canvas, row - pose.Lift, column, BodyPixel(row, column, pose.Paws));
            }
        }

        for (var row = 0; row < HeadRows; row++)
        {
            for (var column = 0; column < Width; column++)
            {
                Put(canvas, row + pose.HeadDrop - pose.Lift, column + pose.HeadShift, HeadPixel(row, column, pose.EyesClosed));
            }
        }
    }

    private static char HeadPixel(int row, int column, bool eyesClosed)
    {
        var pixel = Dog[row][column];
        if (!eyesClosed || pixel is not ('E' or 'O'))
        {
            return pixel;
        }

        return row == EyeRow ? 'W' : 'K';
    }

    private static char BodyPixel(int row, int column, Legs legs)
    {
        var lifted = legs switch
        {
            Legs.LeftUp => column < FrontSplit,
            Legs.RightUp => column is >= FrontSplit and < BodyColumns + 2,
            _ => false,
        };
        if (!lifted || row < LegRow)
        {
            return Dog[row][column];
        }

        return row + 1 < Height ? Dog[row + 1][column] : '.';
    }

    private static void DrawShadow(char[][] canvas, int lift)
    {
        for (var column = 1 + lift; column < Width - 2 - lift; column++)
        {
            Put(canvas, Height, column, 'H');
        }
    }

    private static void DrawDirt(char[][] canvas, double t)
    {
        for (var i = 0; i < DirtPieces; i++)
        {
            var phase = ((t * 1.7) + (i * 0.381)) % 1;
            var spread = 4 + (1.5 * (i % 5));
            var power = 4 + (2 * (i % 4));
            var direction = i % 2 == 0 ? -1 : 1;
            var column = (Width / 2) - 1 + (direction * (6 + (phase * spread)));
            var height = 4 * power * phase * (1 - phase);
            Put(canvas, Height - 1 - (int)Math.Round(height), (int)Math.Round(column), i % 3 == 0 ? 'M' : 'D');
        }

        Stamp(canvas, ["....DDDDDMDDDDDDMDD.....", "..DDMDDDDDDDMDDDDDDDMD.."], Height - 1, 0);
    }

    private static void DrawSparkles(char[][] canvas, double t)
    {
        (int Row, int Column)[] places = [(1, -3), (11, 27), (17, -2), (-2, 25), (-3, 12)];
        for (var i = 0; i < places.Length; i++)
        {
            var (row, column) = places[i];
            var phase = ((t / 0.6) + (i * 0.4)) % 1;
            if (phase < 0.6)
            {
                Put(canvas, row, column, 'Y');
            }

            if (phase is > 0.15 and < 0.45)
            {
                Stamp(canvas, [".Y.", "Y.Y", ".Y."], row - 1, column - 1);
            }
        }
    }

    private static void Stamp(char[][] canvas, string[] rows, int row, int column)
    {
        for (var r = 0; r < rows.Length; r++)
        {
            for (var c = 0; c < rows[r].Length; c++)
            {
                Put(canvas, row + r, column + c, rows[r][c]);
            }
        }
    }

    private static void Put(char[][] canvas, int row, int column, char pixel)
    {
        var y = row + Top;
        var x = column + Side;
        if (pixel != '.' && y >= 0 && y < CanvasHeight && x >= 0 && x < CanvasWidth)
        {
            canvas[y][x] = pixel;
        }
    }

    private sealed record Pose(int HeadDrop, int HeadShift, int Lift, Legs Paws, int TailFrame, bool EyesClosed, int? PaperRow);
}
