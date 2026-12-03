namespace Idefix.Core.Markdown;

public interface ISectionSearch
{
    Task<IReadOnlyList<DocumentSection>> SearchAsync(string query, IReadOnlyList<DocumentSection> sections, int limit, CancellationToken cancellationToken);
}
