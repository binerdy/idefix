using Idefix.Core.Pictures;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;

namespace Idefix.Infrastructure.Pictures;

public sealed class ChatModelPictureReader(Kernel kernel, string model) : IPictureReader
{
    private const string PagePrompt =
        "Write out all text on this page as Markdown, in reading order and in its original language. "
        + "Use # headings where the page has headings, and tables for tables. Do not translate, summarise or comment. "
        + "Describe charts and pictures briefly, with their labels and values. Mark unreadable words as [unreadable]; never guess. "
        + "If there are only logos or decoration, answer with the single word " + PictureText.Nothing + ".";

    private const string IllustrationPrompt =
        "Describe the pictures, charts and diagrams in this image so that someone can find and use their content through text search. "
        + "Write in the language used in the image. Include the title, axis labels, legend and the values you can read; never guess values. "
        + "Do not repeat ordinary paragraphs. If there are only logos or decoration, answer with the single word " + PictureText.Nothing + ".";

    public string Model => model;

    public async Task<string> ReadAsync(DocumentPicture picture, PictureKind kind, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(picture);
        var history = new ChatHistory();
        history.AddUserMessage(
        [
            new TextContent(kind == PictureKind.PageWithLittleText ? PagePrompt : IllustrationPrompt),
            new ImageContent(picture.Data, picture.MediaType),
        ]);

        var reply = await kernel.GetRequiredService<IChatCompletionService>().GetChatMessageContentAsync(history, kernel: kernel, cancellationToken: cancellationToken);
        if (string.Equals(reply.Metadata?.GetValueOrDefault("FinishReason")?.ToString(), "Length", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("The model stopped before the end of the page.");
        }

        return PictureText.Clean(reply.Content ?? string.Empty);
    }
}
