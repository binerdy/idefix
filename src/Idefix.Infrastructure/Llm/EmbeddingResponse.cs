namespace Idefix.Infrastructure.Llm;

internal sealed record EmbeddingResponse(IReadOnlyList<EmbeddingItem> Data);
