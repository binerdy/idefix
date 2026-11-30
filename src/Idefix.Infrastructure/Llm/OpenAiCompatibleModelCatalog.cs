using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using Idefix.Core.Settings;
using Idefix.Infrastructure.Persistence;

namespace Idefix.Infrastructure.Llm;

public sealed partial class OpenAiCompatibleModelCatalog(HttpClient httpClient) : IModelCatalog
{
    public async Task<ModelListing> ListModelsAsync(LlmSettings settings, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var endpoint = LlmSettings.AsBaseAddress(settings.EffectiveEndpoint);
        using var response = await this.RequestAsync(endpoint, settings.ApiKey, cancellationToken);

        // Users often paste the server's base URL; OpenAI-compatible APIs usually live one level deeper under /v1.
        if (!IsModelList(response) && !VersionSegment().IsMatch(endpoint.AbsolutePath))
        {
            var versioned = new Uri(endpoint, "v1/");
            using var retry = await this.RequestAsync(versioned, settings.ApiKey, cancellationToken);
            if (IsModelList(retry))
            {
                return new ModelListing(await ReadAsync(retry, cancellationToken), versioned);
            }
        }

        response.EnsureSuccessStatusCode();
        return new ModelListing(await ReadAsync(response, cancellationToken), endpoint);
    }

    private static bool IsModelList(HttpResponseMessage response) =>
        response.IsSuccessStatusCode
        && response.Content.Headers.ContentType?.MediaType?.Contains("json", StringComparison.OrdinalIgnoreCase) == true;

    private static async Task<IReadOnlyList<string>> ReadAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var models = await response.Content.ReadFromJsonAsync(IdefixJsonContext.Default.ModelList, cancellationToken);
        return models?.Data.Select(m => m.Id).Order(StringComparer.OrdinalIgnoreCase).ToList() ?? [];
    }

    [GeneratedRegex(@"/v\d+/$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex VersionSegment();

    private async Task<HttpResponseMessage> RequestAsync(Uri endpoint, string apiKey, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(endpoint, "models"));
        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        }

        return await httpClient.SendAsync(request, cancellationToken);
    }
}
