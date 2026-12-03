using System.Security.Cryptography;
using System.Text;
using Idefix.Core.Knowledge;
using Idefix.Core.Markdown;

namespace Idefix.Infrastructure.Search;

public sealed class EmbeddingIndex : IDisposable
{
    private const int BatchSize = 16;
    private const int FormatVersion = 1;

    // Long sections exceed what small embedding models accept; the start of a section carries most of its topic.
    private const int MaxCharacters = 6_000;

    private readonly IEmbeddingClient client;
    private readonly string path;
    private readonly SemaphoreSlim gate = new(1, 1);
    private Dictionary<string, Entry>? entries;

    public EmbeddingIndex(string directory, IEmbeddingClient client)
    {
        ArgumentNullException.ThrowIfNull(client);
        this.client = client;
        this.path = Path.Combine(directory, FileNameFor(client.Model));
    }

    public int Embedded { get; private set; }

    public async Task EnsureAsync(IReadOnlyList<DocumentSection> sections, IProgress<LibraryProgress>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sections);
        await this.gate.WaitAsync(cancellationToken);
        try
        {
            var known = this.Load();
            var missing = sections.Where(s => !known.TryGetValue(Key(s), out var entry) || entry.ContentHash != Hash(s)).ToList();
            for (var start = 0; start < missing.Count; start += BatchSize)
            {
                progress?.Report(new LibraryProgress(start, missing.Count));
                var batch = missing.Skip(start).Take(BatchSize).ToList();
                var vectors = await this.client.EmbedAsync([.. batch.Select(TextOf)], cancellationToken);
                for (var i = 0; i < batch.Count; i++)
                {
                    known[Key(batch[i])] = new Entry(Hash(batch[i]), vectors[i]);
                }

                this.Embedded += batch.Count;
                this.Save(known);
            }

            var current = sections.Select(Key).ToHashSet(StringComparer.Ordinal);
            var stale = known.Keys.Where(k => !current.Contains(k)).ToList();
            if (stale.Count > 0)
            {
                foreach (var key in stale)
                {
                    known.Remove(key);
                }

                this.Save(known);
            }
        }
        finally
        {
            this.gate.Release();
        }
    }

    public async Task<IReadOnlyList<DocumentSection>> RankAsync(string query, IReadOnlyList<DocumentSection> sections, CancellationToken cancellationToken)
    {
        await this.EnsureAsync(sections, progress: null, cancellationToken);
        var question = (await this.client.EmbedAsync([query], cancellationToken))[0];
        var known = this.Load();
        var ranked = sections
            .Where(s => known.ContainsKey(Key(s)))
            .Select(s => (Section: s, Score: RankFusion.Cosine(question, known[Key(s)].Vector.Span)))
            .OrderByDescending(hit => hit.Score)
            .Select(hit => hit.Section);
        return [.. ranked];
    }

    public void Dispose() => this.gate.Dispose();

    private static string Key(DocumentSection section) => $"{section.DocumentKey}#{section.Index}";

    private static string Hash(DocumentSection section) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(TextOf(section))));

    private static string TextOf(DocumentSection section)
    {
        var text = $"{section.FileName} › {section.Title}\n{section.Markdown}";
        return text.Length <= MaxCharacters ? text : text[..MaxCharacters];
    }

    private static string FileNameFor(string model) =>
        string.Concat(model.Select(c => char.IsLetterOrDigit(c) || c is '-' or '.' ? c : '_')) + ".vectors";

    private Dictionary<string, Entry> Load()
    {
        if (this.entries is { } loaded)
        {
            return loaded;
        }

        this.entries = [with(StringComparer.Ordinal)];
        if (!File.Exists(this.path))
        {
            return this.entries;
        }

        try
        {
            using var reader = new BinaryReader(File.OpenRead(this.path), Encoding.UTF8);
            if (reader.ReadInt32() != FormatVersion)
            {
                return this.entries;
            }

            var count = reader.ReadInt32();
            for (var i = 0; i < count; i++)
            {
                var key = reader.ReadString();
                var hash = reader.ReadString();
                var vector = new float[reader.ReadInt32()];
                for (var d = 0; d < vector.Length; d++)
                {
                    vector[d] = reader.ReadSingle();
                }

                this.entries[key] = new Entry(hash, vector);
            }
        }
        catch (EndOfStreamException)
        {
            this.entries.Clear();
        }

        return this.entries;
    }

    private void Save(Dictionary<string, Entry> known)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(this.path)!);
        var temporary = this.path + ".tmp";
        using (var writer = new BinaryWriter(File.Create(temporary), Encoding.UTF8))
        {
            writer.Write(FormatVersion);
            writer.Write(known.Count);
            foreach (var (key, entry) in known)
            {
                writer.Write(key);
                writer.Write(entry.ContentHash);
                writer.Write(entry.Vector.Length);
                foreach (var value in entry.Vector.Span)
                {
                    writer.Write(value);
                }
            }
        }

        File.Move(temporary, this.path, overwrite: true);
    }

    private sealed record Entry(string ContentHash, ReadOnlyMemory<float> Vector);
}
