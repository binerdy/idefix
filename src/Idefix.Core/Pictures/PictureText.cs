using System.Text.RegularExpressions;
using Idefix.Core.Documents;

namespace Idefix.Core.Pictures;

public static partial class PictureText
{
    public const string Marker = "*Read from an image by a model:*";
    public const string Nothing = "NOTHING";

    public static string Clean(string answer)
    {
        var text = CommentPattern().Replace(ThinkingPattern().Replace(answer, string.Empty), string.Empty);
        var lines = text.ReplaceLineEndings("\n").Split('\n')
            .Where(l => !string.IsNullOrWhiteSpace(l) && !l.TrimStart().StartsWith("```", StringComparison.Ordinal))
            .Select(l => l.TrimEnd());
        var cleaned = string.Join('\n', lines).Trim();
        return string.Equals(cleaned.Trim('.', '*', '"'), Nothing, StringComparison.OrdinalIgnoreCase) ? string.Empty : cleaned;
    }

    public static ParsedDocument Apply(ParsedDocument document, IReadOnlyDictionary<string, string> texts) =>
        texts.Count == 0 ? document : new ParsedDocument(document.Pages.Select(p => Apply(p, texts)).ToList());

    private static DocumentPage Apply(DocumentPage page, IReadOnlyDictionary<string, string> texts)
    {
        var found = page.PictureIds.Select(texts.GetValueOrDefault).Where(t => !string.IsNullOrWhiteSpace(t)).ToList();
        if (found.Count == 0)
        {
            return page;
        }

        var lines = page.Lines.ToList();
        foreach (var text in found)
        {
            var parsed = text!.Split('\n').Select(l => ToLine(l, keepHeading: page.HasLittleText)).ToList();
            parsed.Insert(parsed[0].IsHeading ? 1 : 0, new TextLine(0, Marker, Bounds: null, FromPicture: true));
            lines.AddRange(parsed);
        }

        return page with { Lines = lines.Select((l, i) => l with { Number = i + 1 }).ToList() };
    }

    private static TextLine ToLine(string line, bool keepHeading)
    {
        var heading = HeadingPattern().Match(line);
        if (!heading.Success)
        {
            return new TextLine(0, line, Bounds: null, FromPicture: true);
        }

        var level = keepHeading ? heading.Groups["level"].Length : 0;
        return new TextLine(0, heading.Groups["text"].Value, Bounds: null, level, FromPicture: true);
    }

    [GeneratedRegex(@"^\s*(?<level>#{1,6})\s+(?<text>\S.*)$", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex HeadingPattern();

    [GeneratedRegex("<think>.*?</think>", RegexOptions.Singleline | RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ThinkingPattern();

    // Page markers in the Markdown sections are HTML comments; text from a picture must not be able to fake one.
    [GeneratedRegex("<!--.*?-->|<!--|-->", RegexOptions.Singleline, matchTimeoutMilliseconds: 1000)]
    private static partial Regex CommentPattern();
}
