namespace Idefix.Core.Pictures;

public interface IPictureReader
{
    string Model { get; }

    Task<string> ReadAsync(DocumentPicture picture, PictureKind kind, CancellationToken cancellationToken);
}
