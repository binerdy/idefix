using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Idefix.Core.Documents;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;

namespace Idefix.Infrastructure.Parsing;

public static class PdfPictures
{
    private const string Prefix = "page-";
    private const int MinimumShapes = 6;
    private const double MinimumArea = 0.03;
    private const double MinimumSide = 0.08;
    private const double WholePage = 0.9;
    private const double ThinLine = 2;

    public static string PageId(int number) => string.Create(CultureInfo.InvariantCulture, $"{Prefix}{number}");

    public static int PageNumber(string pictureId)
    {
        ArgumentNullException.ThrowIfNull(pictureId);
        return int.Parse(pictureId.AsSpan(Prefix.Length), CultureInfo.InvariantCulture);
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "An image PdfPig cannot decode must not hide the text of the page.")]
    internal static bool IsWorthReading(Page page, int words)
    {
        try
        {
            return page.GetImages().Any(i => IsSignificant(i.BoundingBox, page, words)) || HasDrawing(page);
        }
        catch (Exception)
        {
            return true;
        }
    }

    // With enough text on the page, a page-sized image is a background or a scan that already carries its text.
    private static bool IsSignificant(PdfRectangle box, Page page, int words)
    {
        var (width, height) = (Math.Abs(box.Width) / page.Width, Math.Abs(box.Height) / page.Height);
        var area = width * height;
        return width >= MinimumSide && height >= MinimumSide && area >= MinimumArea && (area < WholePage || words < DocumentPage.FewWords);
    }

    private static bool HasDrawing(Page page)
    {
        var shapes = page.Paths
            .Where(p => !p.IsClipping)
            .Select(p => p.GetBoundingRectangle())
            .OfType<PdfRectangle>()
            .Where(b => Math.Abs(b.Width) > ThinLine && Math.Abs(b.Height) > ThinLine && Math.Abs(b.Width) < page.Width * WholePage)
            .ToList();
        if (shapes.Count < MinimumShapes)
        {
            return false;
        }

        var left = shapes.Min(b => b.Left);
        var bottom = shapes.Min(b => b.Bottom);
        return IsSignificant(new PdfRectangle(left, bottom, shapes.Max(b => b.Right), shapes.Max(b => b.Top)), page, words: 0);
    }
}
