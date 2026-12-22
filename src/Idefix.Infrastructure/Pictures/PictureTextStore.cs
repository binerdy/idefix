using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Idefix.Core.Knowledge;
using Idefix.Infrastructure.Persistence;

namespace Idefix.Infrastructure.Pictures;

public sealed class PictureTextStore(string directory, string model)
{
    private const int Version = 1;

    private static readonly Dictionary<string, string> None = [];

    private readonly ConcurrentDictionary<string, StoredPictureTexts?> loaded = new(StringComparer.Ordinal);

    public IReadOnlyDictionary<string, string> Get(KnowledgeDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var stored = this.loaded.GetOrAdd(document.Key, key => Read(this.PathFor(key)));
        return stored is not null && stored.Source == document.Fingerprint && stored.Model == model && stored.Version == Version ? stored.Texts : None;
    }

    public void Add(KnowledgeDocument document, string pictureId, string text)
    {
        var texts = new Dictionary<string, string>(this.Get(document), StringComparer.Ordinal) { [pictureId] = text };
        var stored = new StoredPictureTexts(document.Fingerprint, model, Version, texts);
        Directory.CreateDirectory(directory);
        var path = this.PathFor(document.Key);
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(stored, IdefixJsonContext.Default.StoredPictureTexts));
        File.Move(path + ".tmp", path, overwrite: true);
        this.loaded[document.Key] = stored;
    }

    public void Prune(IEnumerable<KnowledgeDocument> present)
    {
        var expected = present.Select(d => this.PathFor(d.Key)).ToHashSet(StringComparer.OrdinalIgnoreCase);

        // An empty list usually means the folder is unreachable, e.g. a disconnected drive.
        if (expected.Count == 0 || !Directory.Exists(directory))
        {
            return;
        }

        foreach (var stale in Directory.GetFiles(directory, "*.json").Where(f => !expected.Contains(f)))
        {
            File.Delete(stale);
        }
    }

    private static StoredPictureTexts? Read(string path)
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize(File.ReadAllText(path), IdefixJsonContext.Default.StoredPictureTexts) : null;
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            return null;
        }
    }

    private string PathFor(string key) =>
        Path.Combine(directory, Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key)))[..32] + ".json");
}
