namespace Idefix.Core.Markdown;

public interface IEmbeddingClient
{
    string Model { get; }

    Task<IReadOnlyList<float[]>> EmbedAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken);
}
