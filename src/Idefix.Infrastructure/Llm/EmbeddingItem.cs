namespace Idefix.Infrastructure.Llm;

internal sealed record EmbeddingItem(int Index, IReadOnlyList<float> Embedding);
