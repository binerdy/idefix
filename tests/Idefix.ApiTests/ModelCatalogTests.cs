using System.Net;
using System.Text;
using Idefix.Core.Settings;
using Idefix.Infrastructure.Llm;

namespace Idefix.ApiTests;

public sealed class ModelCatalogTests
{
    [Fact]
    public async Task OllamaModelsAreDiscoveredFromTheOpenAiCompatibleEndpoint()
    {
        using var handler = new RecordingHandler("""{"object":"list","data":[{"id":"qwen3:8b"},{"id":"llama3.3"}]}""");
        using var client = new HttpClient(handler);
        var catalog = new OpenAiCompatibleModelCatalog(client);

        var listing = await catalog.ListModelsAsync(LlmSettings.Default with { ApiKey = "local" }, TestContext.Current.CancellationToken);

        Assert.Equal(["llama3.3", "qwen3:8b"], listing.Models);
        Assert.Equal(new Uri("http://localhost:11434/v1/", UriKind.Absolute), listing.Endpoint);
        Assert.Equal(new Uri("http://localhost:11434/v1/models", UriKind.Absolute), handler.Request!.RequestUri);
        Assert.Equal("Bearer local", handler.Request.Headers.Authorization!.ToString());
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, "application/json", "{}")]
    [InlineData(HttpStatusCode.OK, "text/html", "<html>Welcome</html>")]
    public async Task ABaseUrlWithoutVersionFindsTheModelsUnderV1(HttpStatusCode baseStatus, string baseType, string baseBody)
    {
        using var handler = new RoutingHandler(new Dictionary<string, (HttpStatusCode, string, string)>
        {
            ["https://llm.example.org/gateway/models"] = (baseStatus, baseType, baseBody),
            ["https://llm.example.org/gateway/v1/models"] = (HttpStatusCode.OK, "application/json", """{"object":"list","data":[{"id":"chat-large","owned_by":"lab"}]}"""),
        });
        using var client = new HttpClient(handler);
        var settings = new LlmSettings(LlmProviderKind.OpenAICompatible, new Uri("https://llm.example.org/gateway", UriKind.Absolute), "key", string.Empty);

        var listing = await new OpenAiCompatibleModelCatalog(client).ListModelsAsync(settings, TestContext.Current.CancellationToken);

        Assert.Equal(["chat-large"], listing.Models);
        Assert.Equal(new Uri("https://llm.example.org/gateway/v1/", UriKind.Absolute), listing.Endpoint);
    }

    [Fact]
    public async Task AnUnauthorizedKeyIsReportedInsteadOfGuessingAnotherUrl()
    {
        using var handler = new RoutingHandler(new Dictionary<string, (HttpStatusCode, string, string)>
        {
            ["https://llm.example.org/v1/models"] = (HttpStatusCode.Unauthorized, "application/json", "{}"),
        });
        using var client = new HttpClient(handler);
        var settings = new LlmSettings(LlmProviderKind.OpenAICompatible, new Uri("https://llm.example.org/v1/", UriKind.Absolute), "wrong", string.Empty);

        var error = await Assert.ThrowsAsync<HttpRequestException>(() => new OpenAiCompatibleModelCatalog(client).ListModelsAsync(settings, TestContext.Current.CancellationToken));

        Assert.Equal(HttpStatusCode.Unauthorized, error.StatusCode);
        Assert.Single(handler.Requested);
    }

    [Theory]
    [InlineData("chat-old", true)]
    [InlineData("chat-large", false)]
    [InlineData("", false)]
    public void ASavedModelThatIsNoLongerOfferedIsRetired(string saved, bool retired)
    {
        var listing = new ModelListing(["chat-large", "chat-small"], new Uri("https://llm.example.org/v1/", UriKind.Absolute));

        Assert.Equal(retired, listing.HasRetired(saved));
        Assert.False(listing with { Models = [] } is { } empty && empty.HasRetired("chat-old"));
    }

    [Fact]
    public void OllamaRequiresAnApiKeyToFunction()
    {
        var settings = IdefixSettings.CreateDefault("C:/Users/test", "Anna") with
        {
            Llm = LlmSettings.Default with { ChatModel = "llama3.3" },
        };

        Assert.Contains(SettingsIssue.ApiKeyMissing, SettingsValidator.Validate(settings));
        Assert.Empty(SettingsValidator.Validate(settings with { Llm = settings.Llm with { ApiKey = "x" } }));
    }

    private sealed class RoutingHandler(Dictionary<string, (HttpStatusCode Status, string MediaType, string Body)> routes) : HttpMessageHandler
    {
        public List<Uri> Requested { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            this.Requested.Add(request.RequestUri!);
            var (status, mediaType, body) = routes.TryGetValue(request.RequestUri!.AbsoluteUri, out var route)
                ? route
                : (HttpStatusCode.NotFound, "text/plain", "missing");
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, mediaType) });
        }
    }

    private sealed class RecordingHandler(string json) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            this.Request = request;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json"),
            });
        }
    }
}
