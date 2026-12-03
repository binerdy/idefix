using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Idefix.ApiTests.Support;
using Idefix.Core.Markdown;
using Idefix.Core.Settings;
using Idefix.Infrastructure.Llm;
using Idefix.Infrastructure.Persistence;
using Idefix.Infrastructure.Search;

namespace Idefix.ApiTests;

public sealed class MeaningSearchTests : IDisposable
{
    private static readonly DocumentSection[] Sections =
    [
        Section(1, "Kündigung", "Die Kündigungsfrist für Mietverträge beträgt drei Monate."),
        Section(2, "Zopf", "Für den Zopf braucht es Butter, Mehl und Hefe."),
        Section(3, "Parkplätze", "Pro Einfamilienhaus sind zwei Abstellplätze nötig."),
    ];

    private readonly TempDirectory root = new();
    private readonly LuceneSectionSearch keywords = new();
    private readonly TopicEmbeddings embeddings = new();
    private readonly CancellationToken cancellation = TestContext.Current.CancellationToken;

    [Fact]
    public async Task MeaningFindsASectionThatSharesNoWordWithTheQuestion()
    {
        using var index = new EmbeddingIndex(this.root.Path, this.embeddings);
        var search = new HybridSectionSearch(this.keywords, index);

        var found = await search.SearchAsync("How do I bake bread?", Sections, 1, this.cancellation);

        Assert.Empty(this.keywords.Search("How do I bake bread?", Sections, 3));
        Assert.Equal("Zopf", Assert.Single(found).Title);
    }

    [Fact]
    public async Task KeywordHitsStayOnTopWhenBothAgree()
    {
        using var index = new EmbeddingIndex(this.root.Path, this.embeddings);

        var found = await new HybridSectionSearch(this.keywords, index).SearchAsync("Kündigungsfrist Mietvertrag", Sections, 3, this.cancellation);

        Assert.Equal("Kündigung", found[0].Title);
    }

    [Fact]
    public async Task SectionsAreEmbeddedOnceAndTheIndexSurvivesARestart()
    {
        using (var first = new EmbeddingIndex(this.root.Path, this.embeddings))
        {
            await first.EnsureAsync(Sections, progress: null, this.cancellation);
            Assert.Equal(3, first.Embedded);
        }

        var edited = Sections.Select(s => s.Index == 3 ? s with { Markdown = "Pro Haus ein Veloabstellplatz." } : s).ToList();
        using var second = new EmbeddingIndex(this.root.Path, this.embeddings);
        await second.EnsureAsync(edited, progress: null, this.cancellation);

        Assert.Equal(1, second.Embedded);
        Assert.Equal(4, this.embeddings.Texts);
        Assert.Single(Directory.GetFiles(this.root.Path, "*.vectors"));
    }

    [Fact]
    public async Task AnotherEmbeddingModelGetsItsOwnIndex()
    {
        using var first = new EmbeddingIndex(this.root.Path, this.embeddings);
        await first.EnsureAsync(Sections, progress: null, this.cancellation);
        using var second = new EmbeddingIndex(this.root.Path, new TopicEmbeddings { Model = "other/embed:v2" });
        await second.EnsureAsync(Sections, progress: null, this.cancellation);

        Assert.Equal(3, second.Embedded);
        Assert.Equal(["other_embed_v2.vectors", "topic-embed.vectors"], Directory.GetFiles(this.root.Path, "*.vectors").Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task AnUnreachableEmbeddingModelFallsBackToKeywords()
    {
        using var index = new EmbeddingIndex(this.root.Path, new TopicEmbeddings { Fails = true });
        var search = new HybridSectionSearch(this.keywords, index);

        var found = await search.SearchAsync("Kündigungsfrist", Sections, 3, this.cancellation);

        Assert.Equal("Kündigung", Assert.Single(found).Title);
        Assert.Contains("unreachable", search.LastFailure, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheEmbeddingsEndpointIsCalledWithModelAndTexts()
    {
        using var handler = new EmbeddingsServer();
        using var client = new HttpClient(handler);
        var settings = new LlmSettings(LlmProviderKind.OpenAICompatible, new Uri("https://llm.example.org/v1/", UriKind.Absolute), "key", "chat", EmbeddingModel: "embed-small");

        var vectors = await new OpenAiCompatibleEmbeddingClient(client, settings).EmbedAsync(["a", "bb"], this.cancellation);

        Assert.Equal(new Uri("https://llm.example.org/v1/embeddings", UriKind.Absolute), handler.Request!.RequestUri);
        Assert.Equal("Bearer key", handler.Request.Headers.Authorization!.ToString());
        var body = JsonNode.Parse(handler.Body!)!;
        Assert.Equal("embed-small", (string?)body["model"]);
        Assert.Equal(["a", "bb"], body["input"]!.AsArray().Select(n => (string?)n));
        Assert.Equal([[1f], [2f]], vectors);
    }

    [Fact]
    public void RankFusionRewardsAgreementAndCosineMeasuresDirection()
    {
        IReadOnlyList<string> keywordRanking = ["a", "b"];
        IReadOnlyList<string> meaningRanking = ["b", "c"];

        Assert.Equal(["b", "a", "c"], RankFusion.Fuse(keywordRanking, meaningRanking));
        Assert.Equal(1, RankFusion.Cosine([1f, 0f], [2f, 0f]), precision: 6);
        Assert.Equal(0, RankFusion.Cosine([1f, 0f], [0f, 3f]), precision: 6);
        Assert.Equal(0, RankFusion.Cosine([1f], [1f, 0f]));
    }

    [Fact]
    public void ProfilesSavedBeforeSearchSettingsExistedLoadWithKeywordSearch()
    {
        var settings = IdefixSettings.CreateDefault("C:/Users/test", "Anna") with { Search = SearchMode.KeywordsAndMeaning };
        var old = JsonNode.Parse(JsonSerializer.Serialize(settings, IdefixJsonContext.Default.IdefixSettings))!.AsObject();
        Assert.True(old.Remove("search") && old["llm"]!.AsObject().Remove("embeddingModel"));

        var loaded = JsonSerializer.Deserialize(old.ToJsonString(), IdefixJsonContext.Default.IdefixSettings)!;

        Assert.Equal(SearchMode.Keywords, loaded.Search);
        Assert.Equal(string.Empty, loaded.Llm.EmbeddingModel);
    }

    public void Dispose()
    {
        this.keywords.Dispose();
        this.root.Dispose();
    }

    private static DocumentSection Section(int index, string title, string text) =>
        new("Wissen/Notizen.pdf", "Wissen", "Notizen.pdf", index, title, index, index, $"# {title}\n\n{text}");

    private sealed class TopicEmbeddings : IEmbeddingClient
    {
        private static readonly string[][] Topics =
        [
            ["kündigung", "miet", "frist", "rent", "lease"],
            ["zopf", "butter", "mehl", "bread", "bake"],
            ["park", "abstellpl", "velo", "car"],
        ];

        public string Model { get; init; } = "topic-embed";

        public bool Fails { get; init; }

        public int Texts { get; private set; }

        public Task<IReadOnlyList<float[]>> EmbedAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken)
        {
            if (this.Fails)
            {
                throw new HttpRequestException("Embedding model unreachable.");
            }

            this.Texts += texts.Count;
            IReadOnlyList<float[]> vectors = [.. texts.Select(Vector)];
            return Task.FromResult(vectors);
        }

        private static float[] Vector(string text)
        {
            return [.. Topics.Select(words => (float)words.Count(w => text.Contains(w, StringComparison.OrdinalIgnoreCase))), 0.01f];
        }
    }

    private sealed class EmbeddingsServer : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }

        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            this.Request = request;
            this.Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            const string Reply = """{"object":"list","data":[{"index":1,"embedding":[2.0]},{"index":0,"embedding":[1.0]}]}""";
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Reply, Encoding.UTF8, "application/json") };
        }
    }
}
