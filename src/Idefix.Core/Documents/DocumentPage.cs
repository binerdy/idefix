namespace Idefix.Core.Documents;

public sealed record DocumentPage(int Number, IReadOnlyList<TextLine> Lines)
{
    public const int FewWords = 20;

    public IReadOnlyList<string> PictureIds { get; init; } = [];

    public bool IsPictureOnly => this.PictureIds.Count > 0 && this.Lines.All(l => string.IsNullOrWhiteSpace(l.Text));

    // Scanners and exports often stamp a few words onto a page that is otherwise one image.
    public bool HasLittleText => this.Lines.Sum(l => l.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length) < FewWords;

    public string Text => string.Join('\n', this.Lines.Select(l => l.Text));
}
