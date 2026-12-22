using Idefix.Core.Agent;
using Idefix.Core.Documents;
using Idefix.Core.Knowledge;
using Idefix.Core.Markdown;
using Idefix.Core.Pictures;
using Idefix.Core.Settings;
using Idefix.Infrastructure.Agent;
using Idefix.Infrastructure.Knowledge;
using Idefix.Infrastructure.Llm;
using Idefix.Infrastructure.Markdown;
using Idefix.Infrastructure.Parsing;
using Idefix.Infrastructure.Pictures;
using Idefix.Infrastructure.Search;

namespace Idefix.Infrastructure;

public sealed class IdefixRuntime : IDisposable
{
    private readonly KnowledgeWatcher watcher;
    private readonly LuceneSectionSearch search;

    private IdefixRuntime(
        IdefixSettings settings,
        IKnowledgeCatalog catalog,
        IDocumentParser parser,
        IDocumentLibrary library,
        ISectionStore sections,
        LuceneSectionSearch search,
        IAnswerEngine answerEngine,
        KnowledgeWatcher watcher,
        EmbeddingIndex? embeddings,
        HybridSectionSearch? hybrid,
        PictureReadingLibrary? pictures)
    {
        this.Settings = settings;
        this.Catalog = catalog;
        this.Parser = parser;
        this.Library = library;
        this.Sections = sections;
        this.AnswerEngine = answerEngine;
        this.search = search;
        this.Embeddings = embeddings;
        this.Hybrid = hybrid;
        this.Pictures = pictures;
        this.watcher = watcher;
        this.watcher.Changed += (_, _) => this.KnowledgeChanged?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? KnowledgeChanged;

    public IdefixSettings Settings { get; }

    public IKnowledgeCatalog Catalog { get; }

    public IDocumentParser Parser { get; }

    public IDocumentLibrary Library { get; }

    public ISectionStore Sections { get; }

    public IAnswerEngine AnswerEngine { get; }

    public EmbeddingIndex? Embeddings { get; }

    public HybridSectionSearch? Hybrid { get; }

    public PictureReadingLibrary? Pictures { get; }

    public static IdefixRuntime Create(IdefixSettings settings, HttpClient httpClient, TimeProvider timeProvider, string dataDirectory, IPictureSource pictureSource)
    {
        Directory.CreateDirectory(settings.RootDirectory);
        var catalog = new FileSystemKnowledgeCatalog();
        var parser = CompositeDocumentParser.CreateDefault();
        var documents = new DocumentLibrary(settings.RootDirectory, catalog, parser);
        var pictures = settings.ReadPictures ? CreatePictureReading(settings.Llm, httpClient, dataDirectory, documents, pictureSource) : null;
        var library = (IDocumentLibrary?)pictures ?? documents;
        var sections = new MarkdownSectionStore();
        var search = new LuceneSectionSearch();
        var usesMeaning = settings.Search == SearchMode.KeywordsAndMeaning && !string.IsNullOrWhiteSpace(settings.Llm.EmbeddingModel);
        var embeddings = usesMeaning
            ? new EmbeddingIndex(Path.Combine(dataDirectory, "embeddings"), new OpenAiCompatibleEmbeddingClient(httpClient, settings.Llm))
            : null;
        var hybrid = embeddings is null ? null : new HybridSectionSearch(search, embeddings);
        var engine = new SemanticKernelAnswerEngine(
            LlmClients.CreateKernel(settings.Llm, httpClient),
            library,
            sections,
            (ISectionSearch?)hybrid ?? search,
            new AnswerEngineOptions(settings.PrePrompt, settings.Llm.MaxContextTokens),
            timeProvider);
        var watcher = new KnowledgeWatcher(settings.RootDirectory, TimeSpan.FromSeconds(2), timeProvider);
        return new IdefixRuntime(settings, catalog, parser, library, sections, search, engine, watcher, embeddings, hybrid, pictures);
    }

    public IReadOnlyList<KnowledgePlugin> Plugins() => this.Catalog.DiscoverPlugins(this.Settings.RootDirectory);

    public string ResolveDocumentPath(string documentKey) =>
        Path.Combine(this.Settings.RootDirectory, documentKey.Replace('/', Path.DirectorySeparatorChar));

    public void Dispose()
    {
        this.watcher.Dispose();
        this.search.Dispose();
        this.Embeddings?.Dispose();
        (this.Sections as IDisposable)?.Dispose();
    }

    private static PictureReadingLibrary CreatePictureReading(LlmSettings llm, HttpClient httpClient, string dataDirectory, DocumentLibrary documents, IPictureSource source)
    {
        var model = llm.EffectivePictureModel;
        var reader = new ChatModelPictureReader(LlmClients.CreateKernel(llm with { ChatModel = model }, httpClient), model);
        return new PictureReadingLibrary(documents, source, reader, new PictureTextStore(Path.Combine(dataDirectory, "pictures"), model));
    }
}
