namespace Idefix.Infrastructure.Llm;

internal sealed record EmbeddingRequest(string Model, IReadOnlyList<string> Input);
