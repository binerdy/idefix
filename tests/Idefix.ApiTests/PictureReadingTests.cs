using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Idefix.ApiTests.Support;
using Idefix.Core.Documents;
using Idefix.Core.Pictures;
using Idefix.Core.Settings;
using Idefix.Infrastructure.Knowledge;
using Idefix.Infrastructure.Llm;
using Idefix.Infrastructure.Markdown;
using Idefix.Infrastructure.Parsing;
using Idefix.Infrastructure.Persistence;
using Idefix.Infrastructure.Pictures;
using UglyToad.PdfPig.Core;

namespace Idefix.ApiTests;

public sealed class PictureReadingTests : IDisposable
{
    private const string LongText = "one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen twenty more";

    private static readonly PdfRectangle Whole = new(0, 0, 595, 842);
    private static readonly PdfRectangle Half = new(60, 300, 500, 650);
    private static readonly PdfRectangle Logo = new(60, 780, 100, 800);

    private readonly TempDirectory root = new();
    private readonly TempDirectory data = new();
    private readonly FakeReader reader = new();
    private readonly CancellationToken cancellation = TestContext.Current.CancellationToken;

    private string PdfPath => Path.Combine(this.root.Path, "Wissen", "Scan.pdf");

    [Fact]
    public void PdfPagesWithScansPicturesOrChartsAreFound()
    {
        TestDocuments.WritePicturePdf(
            this.PdfPath,
            (string.Empty, Whole, 0),
            (LongText, Half, 0),
            (LongText, null, 8),
            (LongText, null, 0),
            (LongText, Logo, 0),
            (LongText, Whole, 0),
            ("Scanned by a device", Whole, 0),
            (string.Empty, null, 0));

        var pages = new PdfDocumentParser().Parse(this.PdfPath).Pages;

        Assert.Equal([1, 2, 3, 7], pages.Where(p => p.PictureIds.Count > 0).Select(p => p.Number));
        Assert.Equal([1], pages.Where(p => p.IsPictureOnly).Select(p => p.Number));
        Assert.Equal(7, PdfPictures.PageNumber(Assert.Single(pages[6].PictureIds)));
    }

    [Fact]
    public void WordPicturesAreFoundOnTheirPageWithoutLayoutValuesInTheText()
    {
        var path = TestDocuments.WritePictureDocx(Path.Combine(this.root.Path, "Wissen", "Bild.docx"), "Text", 3_000_000, 2_000_000);

        var pages = new DocxDocumentParser().Parse(path).Pages;

        Assert.Empty(pages[0].PictureIds);
        Assert.Equal("Bild:", pages[1].Text);
        var picture = DocxPictures.Load(path, Assert.Single(pages[1].PictureIds));
        Assert.Equal("image/png", picture.MediaType);
        Assert.Equal(TestDocuments.Png(), picture.Data.ToArray());
    }

    [Fact]
    public void SmallWordPicturesAreIgnored()
    {
        var path = TestDocuments.WritePictureDocx(Path.Combine(this.root.Path, "Wissen", "Logo.docx"), "Text", 300_000, 300_000);

        Assert.All(new DocxDocumentParser().Parse(path).Pages, p => Assert.Empty(p.PictureIds));
    }

    [Fact]
    public async Task PicturesAreReadOnceAndSurviveARestart()
    {
        TestDocuments.WritePicturePdf(this.PdfPath, (string.Empty, Whole, 0), (LongText, Half, 0));

        var first = await this.Library().ReadPicturesAsync(progress: null, this.cancellation);
        var second = await this.Library().ReadPicturesAsync(progress: null, this.cancellation);

        Assert.Equal(new PictureReadingResult(2, 0, null), first);
        Assert.Equal(new PictureReadingResult(0, 0, null), second);
        Assert.Equal([PictureKind.PageWithLittleText, PictureKind.Illustration], this.reader.Kinds);
    }

    [Fact]
    public async Task AChangedFileOrModelIsReadAgain()
    {
        TestDocuments.WritePicturePdf(this.PdfPath, (string.Empty, Whole, 0));
        await this.Library().ReadPicturesAsync(progress: null, this.cancellation);

        TestDocuments.Touch(this.PdfPath, new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero));
        Assert.Equal(1, (await this.Library().ReadPicturesAsync(progress: null, this.cancellation)).Read);
        Assert.Equal(1, (await this.Library("other").ReadPicturesAsync(progress: null, this.cancellation)).Read);
    }

    [Fact]
    public async Task FailuresAreReportedStopEarlyAndAreRetriedLater()
    {
        TestDocuments.WritePicturePdf(this.PdfPath, [.. Enumerable.Repeat((string.Empty, (PdfRectangle?)Whole, 0), 5)]);
        this.reader.Fails = true;

        var failed = await this.Library().ReadPicturesAsync(progress: null, this.cancellation);

        Assert.Equal(new PictureReadingResult(0, 5, "Model unreachable."), failed);
        Assert.Equal(3, this.reader.Kinds.Count);
        this.reader.Fails = false;
        Assert.Equal(5, (await this.Library().ReadPicturesAsync(progress: null, this.cancellation)).Read);
    }

    [Fact]
    public async Task CancellingKeepsWhatWasAlreadyRead()
    {
        TestDocuments.WritePicturePdf(this.PdfPath, [.. Enumerable.Repeat((string.Empty, (PdfRectangle?)Whole, 0), 3)]);
        using var stop = new CancellationTokenSource();
        this.reader.AfterRead = stop.Cancel;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => this.Library().ReadPicturesAsync(progress: null, stop.Token));

        this.reader.AfterRead = null;
        Assert.Equal(2, (await this.Library().ReadPicturesAsync(progress: null, this.cancellation)).Read);
    }

    [Fact]
    public async Task ReadTextReachesTheSectionsAndCitesOnlyThePage()
    {
        TestDocuments.WritePicturePdf(this.PdfPath, (string.Empty, Whole, 0));
        this.reader.Answer = "# Hausordnung\nDie Waschküche schliesst um 22 Uhr.";
        using var store = new MarkdownSectionStore();
        var library = this.Library();
        Assert.Empty(await store.SynchronizeAsync((await library.LoadAsync(null, null, this.cancellation)).Documents, this.cancellation));

        await library.ReadPicturesAsync(progress: null, this.cancellation);
        var documents = (await library.LoadAsync(null, null, this.cancellation)).Documents;
        var section = Assert.Single(await store.SynchronizeAsync(documents, this.cancellation));

        Assert.Equal("Hausordnung", section.Title);
        Assert.Contains(PictureText.Marker, section.Markdown, StringComparison.Ordinal);
        Assert.Contains("22 Uhr", section.Markdown, StringComparison.Ordinal);
        var citation = Assert.Single(CitationLocator.Resolve("Die Waschküche schliesst um 22 Uhr [Scan.pdf, p. 1].", documents));
        Assert.Equal("Wissen/Scan.pdf", citation.DocumentKey);
        Assert.False(citation.FirstLine > 0);
    }

    [Fact]
    public async Task PictureTextUpdatesSectionsButNeverOverwritesEditedOnes()
    {
        TestDocuments.WritePicturePdf(this.PdfPath, (LongText, Half, 0));
        using var store = new MarkdownSectionStore();
        var library = this.Library();
        var before = (await library.LoadAsync(null, null, this.cancellation)).Documents;
        await store.SynchronizeAsync(before, this.cancellation);
        await library.ReadPicturesAsync(progress: null, this.cancellation);
        var after = (await library.LoadAsync(null, null, this.cancellation)).Documents;

        Assert.Contains(this.reader.Answer, Assert.Single(await store.SynchronizeAsync(after, this.cancellation)).Markdown, StringComparison.Ordinal);
        Assert.DoesNotContain(this.reader.Answer, Assert.Single(await store.SynchronizeAsync(before, this.cancellation)).Markdown, StringComparison.Ordinal);

        var file = Assert.Single(Directory.GetFiles(MarkdownSectionStore.FolderFor(before[0].Document), "*.md"));
        await File.AppendAllTextAsync(file, "My note", this.cancellation);
        Assert.Contains("My note", Assert.Single(await store.SynchronizeAsync(after, this.cancellation)).Markdown, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("NOTHING.", "")]
    [InlineData("<think>a logo?</think>\n```markdown\nUmsatz 2025\n```", "Umsatz 2025")]
    [InlineData("A <!-- page 9 --> B", "A  B")]
    public void AnswersAreCleaned(string answer, string expected) => Assert.Equal(expected, PictureText.Clean(answer));

    [Fact]
    public async Task ThePictureIsSentToTheChatEndpointAsDataUrl()
    {
        using var server = new ChatServer("stop");
        using var client = new HttpClient(server);

        var text = await ChatReader(client).ReadAsync(new DocumentPicture(TestDocuments.Png(), "image/png"), PictureKind.Illustration, this.cancellation);

        Assert.Equal("Ein Balken", text);
        Assert.Equal(new Uri("https://llm.example.org/v1/chat/completions", UriKind.Absolute), server.Address);
        var body = JsonNode.Parse(server.Body!)!;
        Assert.Equal("reader", (string?)body["model"]);
        var parts = body["messages"]![0]!["content"]!.AsArray();
        Assert.Equal("data:image/png;base64," + Convert.ToBase64String(TestDocuments.Png()), (string?)parts[1]!["image_url"]!["url"]);
    }

    [Fact]
    public async Task ACutOffAnswerIsAFailure()
    {
        using var server = new ChatServer("length");
        using var client = new HttpClient(server);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ChatReader(client).ReadAsync(new DocumentPicture(TestDocuments.Png(), "image/png"), PictureKind.PageWithLittleText, this.cancellation));
    }

    [Fact]
    public void ProfilesSavedBeforePictureSettingsExistedKeepItOff()
    {
        var settings = IdefixSettings.CreateDefault("C:/Users/test", "Anna") with { ReadPictures = true };
        var old = JsonNode.Parse(JsonSerializer.Serialize(settings, IdefixJsonContext.Default.IdefixSettings))!.AsObject();
        Assert.True(old.Remove("readPictures") && old["llm"]!.AsObject().Remove("pictureModel"));

        var loaded = JsonSerializer.Deserialize(old.ToJsonString(), IdefixJsonContext.Default.IdefixSettings)!;

        Assert.False(loaded.ReadPictures);
        Assert.Equal("chat", (loaded.Llm with { ChatModel = "chat" }).EffectivePictureModel);
    }

    public void Dispose()
    {
        this.root.Dispose();
        this.data.Dispose();
    }

    private static ChatModelPictureReader ChatReader(HttpClient client)
    {
        var settings = new LlmSettings(LlmProviderKind.OpenAICompatible, new Uri("https://llm.example.org/v1/", UriKind.Absolute), "key", "reader");
        return new ChatModelPictureReader(LlmClients.CreateKernel(settings, client), "reader");
    }

    private PictureReadingLibrary Library(string model = "reader") => new(
        new DocumentLibrary(this.root.Path, new FileSystemKnowledgeCatalog(), CompositeDocumentParser.CreateDefault()),
        new FakeSource(),
        this.reader,
        new PictureTextStore(this.data.Path, model));

    private sealed class FakeSource : IPictureSource
    {
        public Task<DocumentPicture> LoadAsync(string path, string pictureId, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(new DocumentPicture(TestDocuments.Png(), "image/png"));
        }
    }

    private sealed class FakeReader : IPictureReader
    {
        public string Model => "reader";

        public string Answer { get; set; } = "Umsatz 2025: 40 Millionen";

        public bool Fails { get; set; }

        public Action? AfterRead { get; set; }

        public List<PictureKind> Kinds { get; } = [];

        public Task<string> ReadAsync(DocumentPicture picture, PictureKind kind, CancellationToken cancellationToken)
        {
            this.Kinds.Add(kind);
            if (this.Fails)
            {
                throw new HttpRequestException("Model unreachable.");
            }

            this.AfterRead?.Invoke();
            return Task.FromResult(this.Answer);
        }
    }

    private sealed class ChatServer(string finishReason) : HttpMessageHandler
    {
        public Uri? Address { get; private set; }

        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            this.Address = request.RequestUri;
            this.Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            var reply = $$"""{"id":"1","object":"chat.completion","created":1,"model":"reader","choices":[{"index":0,"message":{"role":"assistant","content":"Ein Balken"},"finish_reason":"{{finishReason}}"}]}""";
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(reply, Encoding.UTF8, "application/json") };
        }
    }
}
