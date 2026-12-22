using Idefix.Core.Mascot;

namespace Idefix.ApiTests;

public sealed class PixelTerrierTests
{
    [Fact]
    public void EveryFrameFillsTheSameCanvas()
    {
        for (var t = 0.0; t < PixelTerrier.Cycle; t += 0.05)
        {
            var frame = PixelTerrier.Compose(t);
            Assert.Equal(PixelTerrier.CanvasHeight, frame.Length);
            Assert.All(frame, row => Assert.Equal(PixelTerrier.CanvasWidth, row.Length));
        }
    }

    [Fact]
    public void SittingFrameShowsCollarAndNoPage()
    {
        var frame = PixelTerrier.Compose(0);

        Assert.True(Count(frame, 'R') > 0);
        Assert.Equal(0, Count(frame, 'Q'));
        Assert.Equal(0, Count(frame, 'D'));
    }

    [Fact]
    public void SniffingLowersTheHead()
    {
        Assert.True(FirstRow(PixelTerrier.Compose(0.6), 'N') > FirstRow(PixelTerrier.Compose(0), 'N'));
    }

    [Fact]
    public void DiggingSpraysDirtAndLiftsPaws()
    {
        var left = PixelTerrier.Compose(1.05);
        var right = PixelTerrier.Compose(1.21);

        Assert.True(Count(left, 'D') > 0);
        Assert.NotEqual(Render(left), Render(right));
    }

    [Fact]
    public void TheDogTrotsInPlaceCarryingThePage()
    {
        var first = PixelTerrier.Compose(5.04);
        var second = PixelTerrier.Compose(4.88);

        Assert.True(Count(first, 'Q') > 0);
        Assert.True(Count(second, 'Q') > 0);
        Assert.NotEqual(FirstRow(first, 'N'), FirstRow(second, 'N'));
        Assert.Equal(Bounds(first, 'W').Left, Bounds(second, 'W').Left);
    }

    [Fact]
    public void ThePageComesOutOfTheGroundWithinTheTimeTheSplashIsUsuallyVisible()
    {
        var ground = PixelTerrier.CanvasHeight - 3;

        Assert.Equal(0, Count(PixelTerrier.Compose(1.9), 'Q'));
        Assert.True(Count(PixelTerrier.Compose(2.5), 'Q') > 0);
        Assert.All(Enumerable.Range(0, 160), i => Assert.DoesNotContain(PixelTerrier.Compose(i * 0.05).Skip(ground), row => row.Contains('Q')));
    }

    [Fact]
    public void HoppingLiftsTheDogAndClosesItsEyes()
    {
        var hop = PixelTerrier.Compose(2.8);

        Assert.True(FirstRow(hop, 'R') < FirstRow(PixelTerrier.Compose(0), 'R'));
        Assert.Equal(0, Count(hop, 'E'));
        Assert.True(Count(hop, 'H') < Count(PixelTerrier.Compose(0), 'H'));
    }

    [Fact]
    public void TheWholeHeadMovesWhenSniffing()
    {
        var sitting = PixelTerrier.Compose(0);
        var sniffing = PixelTerrier.Compose(0.45);

        Assert.Equal(Enumerable.Range(0, 14).Select(r => Edge(sitting, r + 5)), Enumerable.Range(0, 14).Select(r => Edge(sniffing, r + 8)));
    }

    [Fact]
    public void TheCycleLoops()
    {
        Assert.Equal(Render(PixelTerrier.Compose(0.2)), Render(PixelTerrier.Compose(PixelTerrier.Cycle + 0.2)));
    }

    private static int Edge(char[][] frame, int row) => Array.LastIndexOf(frame[row], 'K');

    private static int Count(char[][] frame, char pixel) => frame.Sum(row => row.Count(c => c == pixel));

    private static int FirstRow(char[][] frame, char pixel) => Array.FindIndex(frame, row => row.Contains(pixel));

    private static (int Left, int Right) Bounds(char[][] frame, char pixel)
    {
        var columns = frame.SelectMany(row => row.Select((c, i) => (c, i)).Where(p => p.c == pixel).Select(p => p.i)).ToList();
        return (columns.Min(), columns.Max());
    }

    private static string Render(char[][] frame) => string.Join('\n', frame.Select(row => new string(row)));
}
