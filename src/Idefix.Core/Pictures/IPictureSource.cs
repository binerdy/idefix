namespace Idefix.Core.Pictures;

public interface IPictureSource
{
    Task<DocumentPicture> LoadAsync(string path, string pictureId, CancellationToken cancellationToken);
}
