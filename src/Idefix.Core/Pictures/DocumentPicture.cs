namespace Idefix.Core.Pictures;

public sealed record DocumentPicture(ReadOnlyMemory<byte> Data, string MediaType);
