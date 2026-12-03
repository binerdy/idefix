using System.Net.Http.Headers;
using Idefix.Core.Markdown;
using Idefix.Core.Settings;
using Idefix.Infrastructure.Persistence;

namespace Idefix.Infrastructure.Llm;

public sealed class OpenAiCompatibleEmbeddingClient(HttpClient httpClient, LlmSettings settings) : IEmbeddingClient
{
    public string Model => settings.EmbeddingModel;

    public async Task<IReadOnlyList<float[]>> EmbedAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(texts);
        if (texts.Count == 0)
        {
            return [];
        }

        var endpoint = LlmSettings.AsBaseAddress(settings.EffectiveEndpoint);
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(endpoint, "embeddings"))
        {
            Content = JsonContent.Create(new EmbeddingRequest(settings.EmbeddingModel, texts), IdefixJsonContext.Default.EmbeddingRequest),
        };
        if (!string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey);
        }

        using var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync(IdefixJsonContext.Default.EmbeddingResponse, cancellationToken);
        var vectors = body?.Data.OrderBy(d => d.Index).Select(d => d.Embedding.ToArray()).ToList() ?? [];
        if (vectors.Count != texts.Count)
        {
            throw new InvalidOperationException($"The embedding model returned {vectors.Count} vectors for {texts.Count} texts.");
        }

        return vectors;
    }
}
