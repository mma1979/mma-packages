using System.Collections.Concurrent;
using Microsoft.Extensions.VectorData;

namespace Mma.AI;

/// <summary>
/// Standard tenant-aware vector document record compatible with <c>Microsoft.Extensions.VectorData</c>.
/// </summary>
public sealed class MmaVectorDocument
{
    [VectorStoreKey]
    public required string Id { get; init; }

    [VectorStoreData(IsIndexed = true)]
    public string? TenantId { get; init; }

    [VectorStoreData]
    public required string Content { get; init; }

    [VectorStoreData]
    public string? Source { get; init; }

    [VectorStoreVector(1536)]
    public ReadOnlyMemory<float> Embedding { get; init; }
}

/// <summary>
/// Scored search hit returned by <see cref="IMmaVectorSearchStore"/>.
/// </summary>
public sealed record MmaVectorSearchHit(MmaVectorDocument Document, double Score);

/// <summary>
/// Tenant-isolated vector search abstraction for RAG pipelines.
/// </summary>
public interface IMmaVectorSearchStore
{
    Task UpsertAsync(MmaVectorDocument document, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<MmaVectorSearchHit>> SearchAsync(
        ReadOnlyMemory<float> queryEmbedding,
        int topK = 5,
        string? tenantId = null,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Thread-safe in-memory cosine-similarity <see cref="IMmaVectorSearchStore"/> with strict tenant isolation.
/// </summary>
public sealed class InMemoryVectorSearchStore : IMmaVectorSearchStore
{
    private readonly ConcurrentDictionary<string, MmaVectorDocument> _documents = new(StringComparer.Ordinal);

    public Task UpsertAsync(MmaVectorDocument document, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        _documents[document.Id] = document;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<MmaVectorSearchHit>> SearchAsync(
        ReadOnlyMemory<float> queryEmbedding,
        int topK = 5,
        string? tenantId = null,
        CancellationToken cancellationToken = default)
    {
        if (topK <= 0 || queryEmbedding.IsEmpty)
        {
            return Task.FromResult<IReadOnlyList<MmaVectorSearchHit>>([]);
        }

        var query = queryEmbedding.Span;
        var hits = new List<MmaVectorSearchHit>();

        foreach (var doc in _documents.Values)
        {
            if (tenantId is not null && !string.Equals(doc.TenantId, tenantId, StringComparison.Ordinal))
            {
                continue;
            }

            if (doc.Embedding.Length != query.Length)
            {
                continue;
            }

            var score = CosineSimilarity(query, doc.Embedding.Span);
            hits.Add(new MmaVectorSearchHit(doc, score));
        }

        IReadOnlyList<MmaVectorSearchHit> top = hits
            .OrderByDescending(h => h.Score)
            .Take(topK)
            .ToArray();

        return Task.FromResult(top);
    }

    private static double CosineSimilarity(ReadOnlySpan<float> a, ReadOnlySpan<float> b)
    {
        double dot = 0, magA = 0, magB = 0;
        for (int i = 0; i < a.Length; i++)
        {
            dot += a[i] * b[i];
            magA += a[i] * a[i];
            magB += b[i] * b[i];
        }

        var denom = Math.Sqrt(magA) * Math.Sqrt(magB);
        return denom == 0 ? 0 : dot / denom;
    }
}
