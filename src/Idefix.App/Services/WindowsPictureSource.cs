using Idefix.Core.Pictures;
using Idefix.Infrastructure.Parsing;
using Windows.Data.Pdf;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace Idefix.App.Services;

public sealed class WindowsPictureSource : IPictureSource
{
    private const uint MaxSide = 2000;
    private const int MaxDirectBytes = 4_000_000;

    public Task<DocumentPicture> LoadAsync(string path, string pictureId, CancellationToken cancellationToken) =>
        string.Equals(Path.GetExtension(path), ".pdf", StringComparison.OrdinalIgnoreCase)
            ? RenderPageAsync(path, PdfPictures.PageNumber(pictureId), cancellationToken)
            : ConvertAsync(DocxPictures.Load(path, pictureId), cancellationToken);

    private static async Task<DocumentPicture> RenderPageAsync(string path, int number, CancellationToken cancellationToken)
    {
        var file = await StorageFile.GetFileFromPathAsync(Path.GetFullPath(path)).AsTask(cancellationToken);
        var pdf = await PdfDocument.LoadFromFileAsync(file).AsTask(cancellationToken);
        using var page = pdf.GetPage((uint)number - 1);
        using var stream = new InMemoryRandomAccessStream();
        var scale = Math.Min(2, MaxSide / Math.Max(page.Size.Width, page.Size.Height));
        var options = new PdfPageRenderOptions
        {
            DestinationWidth = (uint)Math.Max(1, page.Size.Width * scale),
            DestinationHeight = (uint)Math.Max(1, page.Size.Height * scale),
            BitmapEncoderId = BitmapEncoder.JpegEncoderId,
        };
        await page.RenderToStreamAsync(stream, options).AsTask(cancellationToken);
        return new DocumentPicture(await ReadAsync(stream, cancellationToken), "image/jpeg");
    }

    private static async Task<DocumentPicture> ConvertAsync(DocumentPicture picture, CancellationToken cancellationToken)
    {
        if (picture.MediaType.Contains("emf", StringComparison.OrdinalIgnoreCase)
            || picture.MediaType.Contains("wmf", StringComparison.OrdinalIgnoreCase)
            || picture.MediaType.Contains("svg", StringComparison.OrdinalIgnoreCase))
        {
            throw new NotSupportedException($"Picture format {picture.MediaType} is not supported.");
        }

        using var input = new MemoryStream(picture.Data.ToArray(), writable: false);
        var decoder = await BitmapDecoder.CreateAsync(input.AsRandomAccessStream()).AsTask(cancellationToken);
        var scale = Math.Min(1, (double)MaxSide / Math.Max(decoder.PixelWidth, decoder.PixelHeight));
        if (scale >= 1 && picture.Data.Length <= MaxDirectBytes && picture.MediaType is "image/png" or "image/jpeg")
        {
            return picture;
        }

        var transform = new BitmapTransform
        {
            ScaledWidth = (uint)Math.Max(1, decoder.PixelWidth * scale),
            ScaledHeight = (uint)Math.Max(1, decoder.PixelHeight * scale),
            InterpolationMode = BitmapInterpolationMode.Fant,
        };
        using var bitmap = await decoder.GetSoftwareBitmapAsync(
            BitmapPixelFormat.Bgra8,
            BitmapAlphaMode.Premultiplied,
            transform,
            ExifOrientationMode.IgnoreExifOrientation,
            ColorManagementMode.DoNotColorManage).AsTask(cancellationToken);
        using var output = new InMemoryRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, output).AsTask(cancellationToken);
        encoder.SetSoftwareBitmap(bitmap);
        await encoder.FlushAsync().AsTask(cancellationToken);
        return new DocumentPicture(await ReadAsync(output, cancellationToken), "image/png");
    }

    private static async Task<byte[]> ReadAsync(InMemoryRandomAccessStream stream, CancellationToken cancellationToken)
    {
        stream.Seek(0);
        using var buffer = new MemoryStream();
        await stream.AsStreamForRead().CopyToAsync(buffer, cancellationToken);
        return buffer.ToArray();
    }
}
