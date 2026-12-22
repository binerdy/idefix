using Idefix.Core.Knowledge;

namespace Idefix.Infrastructure.Pictures;

internal sealed record StoredPictureTexts(DocumentFingerprint Source, string Model, int Version, Dictionary<string, string> Texts);
