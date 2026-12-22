using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Drawing;
using DocumentFormat.OpenXml.Packaging;
using Idefix.Core.Pictures;
using ImageData = DocumentFormat.OpenXml.Vml.ImageData;
using Paragraph = DocumentFormat.OpenXml.Wordprocessing.Paragraph;
using Wordprocessing = DocumentFormat.OpenXml.Drawing.Wordprocessing;

namespace Idefix.Infrastructure.Parsing;

public static class DocxPictures
{
    private const long MinimumSideEmu = 540_000;

    public static DocumentPicture Load(string path, string pictureId)
    {
        using var document = WordprocessingDocument.Open(path, isEditable: false);
        var part = document.MainDocumentPart?.ImageParts.FirstOrDefault(p => p.Uri.ToString() == pictureId)
            ?? throw new FileNotFoundException($"The picture {pictureId} is no longer in the document.");
        using var stream = part.GetStream(FileMode.Open, FileAccess.Read);
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return new DocumentPicture(buffer.ToArray(), part.ContentType);
    }

    internal static IEnumerable<string> Find(Paragraph paragraph, MainDocumentPart main)
    {
        var drawn = paragraph.Descendants<Blip>().Where(IsLargeEnough).Select(b => b.Embed?.Value);
        var legacy = paragraph.Descendants<ImageData>().Where(d => !d.Ancestors<AlternateContentFallback>().Any()).Select(d => d.RelationshipId?.Value);
        return drawn.Concat(legacy)
            .Select(id => string.IsNullOrEmpty(id) || !main.TryGetPartById(id, out var part) ? null : part as ImagePart)
            .OfType<ImagePart>()
            .Select(p => p.Uri.ToString());
    }

    internal static bool IsLayout(OpenXmlElement element) =>
        element.NamespaceUri.EndsWith("wordprocessingDrawing", StringComparison.Ordinal);

    private static bool IsLargeEnough(Blip blip)
    {
        var extent = blip.Ancestors<Wordprocessing.Inline>().FirstOrDefault()?.Extent
            ?? blip.Ancestors<Wordprocessing.Anchor>().FirstOrDefault()?.Extent;
        return extent?.Cx is not { } width || extent.Cy is not { } height || Math.Min(width.Value, height.Value) >= MinimumSideEmu;
    }
}
