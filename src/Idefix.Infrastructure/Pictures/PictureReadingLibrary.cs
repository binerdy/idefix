using System.Diagnostics.CodeAnalysis;
using Idefix.Core.Knowledge;
using Idefix.Core.Pictures;

namespace Idefix.Infrastructure.Pictures;

public sealed class PictureReadingLibrary(IDocumentLibrary inner, IPictureSource source, IPictureReader reader, PictureTextStore store) : IDocumentLibrary
{
    private const int MaxFailuresInARow = 3;

    public async Task<LibrarySnapshot> LoadAsync(IReadOnlyCollection<string>? plugins, IProgress<LibraryProgress>? progress, CancellationToken cancellationToken)
    {
        var snapshot = await inner.LoadAsync(plugins, progress, cancellationToken);
        return snapshot with
        {
            Documents = snapshot.Documents.Select(d => d with { Content = PictureText.Apply(d.Content, store.Get(d.Document)) }).ToList(),
        };
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "One unreadable picture must not stop the others; the reason is reported.")]
    public async Task<PictureReadingResult> ReadPicturesAsync(IProgress<LibraryProgress>? progress, CancellationToken cancellationToken)
    {
        var snapshot = await inner.LoadAsync(plugins: null, progress: null, cancellationToken);
        store.Prune(snapshot.Documents.Select(d => d.Document));
        var pending = snapshot.Documents.SelectMany(this.Pending).ToList();
        var read = 0;
        var failuresInARow = 0;
        string? reason = null;
        for (var i = 0; i < pending.Count && failuresInARow < MaxFailuresInARow; i++)
        {
            progress?.Report(new LibraryProgress(pending.Count, i));
            var (document, pictureId, kind) = pending[i];
            try
            {
                var picture = await source.LoadAsync(document.FullPath, pictureId, cancellationToken);
                store.Add(document, pictureId, await reader.ReadAsync(picture, kind, cancellationToken));
                read++;
                failuresInARow = 0;
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                reason = ex.Message;
                failuresInARow++;
            }
        }

        return new PictureReadingResult(read, pending.Count - read, reason);
    }

    private IEnumerable<(KnowledgeDocument Document, string PictureId, PictureKind Kind)> Pending(LoadedDocument loaded)
    {
        var known = store.Get(loaded.Document);
        return loaded.Content.Pages.SelectMany(page => page.PictureIds
            .Where(id => !known.ContainsKey(id))
            .Select(id => (loaded.Document, id, page.HasLittleText ? PictureKind.PageWithLittleText : PictureKind.Illustration)));
    }
}
