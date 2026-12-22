using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;
using PdfPageSize = UglyToad.PdfPig.Content.PageSize;

namespace Idefix.ApiTests.Support;

internal static class TestDocuments
{
    public static string WriteDocx(string path, params string[] pages)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var document = WordprocessingDocument.Create(path, WordprocessingDocumentType.Document);
        var main = document.AddMainDocumentPart();
        var body = new Body();
        for (var i = 0; i < pages.Length; i++)
        {
            foreach (var line in Lines(pages[i]))
            {
                var (text, level) = Heading(line);
                var paragraph = Paragraph(new Text(text));
                if (level > 0)
                {
                    paragraph.PrependChild(new ParagraphProperties { ParagraphStyleId = new ParagraphStyleId { Val = $"Heading{level}" } });
                }

                body.AppendChild(paragraph);
            }

            if (i < pages.Length - 1)
            {
                body.AppendChild(Paragraph(new Break { Type = BreakValues.Page }));
            }
        }

        main.Document = new Document { Body = body };
        main.Document.Save();
        return path;
    }

    public static string WritePdf(string path, params string[] pages)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        foreach (var lines in pages)
        {
            var page = builder.AddPage(PdfPageSize.A4);
            var y = 760d;
            foreach (var line in Lines(lines))
            {
                var (text, level) = Heading(line);
                page.AddText(text, level switch { 1 => 22, 2 => 16, _ => 12 }, new PdfPoint(60, y), font);
                y -= 40;
            }
        }

        File.WriteAllBytes(path, builder.Build());
        return path;
    }

    public static byte[] Png() => Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAIAAACQd1PeAAAADElEQVR4nGP4z8AAAAMBAQDJ/pLvAAAAAElFTkSuQmCC");

    public static string WritePicturePdf(string path, params (string Text, PdfRectangle? Picture, int Bars)[] pages)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        foreach (var (text, picture, bars) in pages)
        {
            var page = builder.AddPage(PdfPageSize.A4);
            if (picture is { } box)
            {
                page.AddPng(Png(), box);
            }

            for (var i = 0; i < bars; i++)
            {
                page.DrawRectangle(new PdfPoint(100 + (i * 40), 300), 25, 40 + (i * 20), 1, fill: true);
            }

            if (text.Length > 0)
            {
                page.AddText(text, 8, new PdfPoint(60, 760), font);
            }
        }

        File.WriteAllBytes(path, builder.Build());
        return path;
    }

    public static string WritePictureDocx(string path, string text, long widthEmu, long heightEmu)
    {
        WriteDocx(path, text, "Bild:");
        using var document = WordprocessingDocument.Open(path, isEditable: true);
        var main = document.MainDocumentPart!;
        var part = main.AddImagePart(ImagePartType.Png);
        using (var stream = new MemoryStream(Png()))
        {
            part.FeedData(stream);
        }

        var drawing = new Drawing($"""
            <w:drawing xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main" xmlns:wp="http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing" xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main" xmlns:pic="http://schemas.openxmlformats.org/drawingml/2006/picture" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><wp:anchor simplePos="0" relativeHeight="1" behindDoc="0" locked="0" layoutInCell="1" allowOverlap="1"><wp:simplePos x="0" y="0"/><wp:positionH relativeFrom="column"><wp:align>center</wp:align></wp:positionH><wp:positionV relativeFrom="paragraph"><wp:posOffset>635000</wp:posOffset></wp:positionV><wp:extent cx="{widthEmu}" cy="{heightEmu}"/><wp:wrapNone/><wp:docPr id="1" name="Bild"/><a:graphic><a:graphicData uri="http://schemas.openxmlformats.org/drawingml/2006/picture"><pic:pic><pic:nvPicPr><pic:cNvPr id="1" name="Bild"/><pic:cNvPicPr/></pic:nvPicPr><pic:blipFill><a:blip r:embed="{main.GetIdOfPart(part)}"/></pic:blipFill><pic:spPr/></pic:pic></a:graphicData></a:graphic></wp:anchor></w:drawing>
            """);
        main.Document!.Body!.Descendants<Paragraph>().Last().AppendChild(new Run()).AppendChild(drawing);
        main.Document.Save();
        return path;
    }

    public static void Touch(string path, DateTimeOffset lastWrite) => File.SetLastWriteTimeUtc(path, lastWrite.UtcDateTime);

    private static string[] Lines(string page) => page.Split('\n');

    private static (string Text, int Level) Heading(string line)
    {
        var level = line.TakeWhile(c => c == '#').Count();
        return level > 0 && line.Length > level && line[level] == ' ' ? (line[(level + 1)..], level) : (line, 0);
    }

    private static Paragraph Paragraph(OpenXmlElement content)
    {
        var run = new Run();
        run.AppendChild(content);
        var paragraph = new Paragraph();
        paragraph.AppendChild(run);
        return paragraph;
    }
}
