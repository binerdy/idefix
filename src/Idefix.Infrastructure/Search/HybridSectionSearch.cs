using System.Diagnostics.CodeAnalysis;
using Idefix.Core.Markdown;

namespace Idefix.Infrastructure.Search;

public sealed class HybridSectionSearch(ISectionSearch keywords, EmbeddingIndex meaning) : ISectionSearch
{
    public string? LastFailure { get; private set; }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "An unreachable embedding model must not stop answers; the keyword search still works.")]
    public async Task<IReadOnlyList<DocumentSection>> SearchAsync(string query, IReadOnlyList<DocumentSection> sections, int limit, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sections);
        var byKeywords = await keywords.SearchAsync(query, sections, sections.Count, cancellationToken);
        try
        {
            var byMeaning = await meaning.RankAsync(query, sections, cancellationToken);
            this.LastFailure = null;
            return [.. RankFusion.Fuse(byKeywords, byMeaning).Take(limit)];
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            this.LastFailure = ex.Message;
            return [.. byKeywords.Take(limit)];
        }
    }
}
