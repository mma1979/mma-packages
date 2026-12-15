using Mma.Common.Infrastructure;

namespace Mma.AI;

/// <summary>
/// Provider-agnostic AI completion, structured JSON output, and embedding service returning <see cref="Result{TValue}"/>.
/// </summary>
public interface IMmaAiService
{
    /// <summary>Generates a text completion from the configured <see cref="Microsoft.Extensions.AI.IChatClient"/>.</summary>
    Task<Result<string>> CompleteAsync(
        string prompt,
        string? systemPrompt = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Generates a schema-constrained structured JSON response and deserializes it into <typeparamref name="T"/>.
    /// </summary>
    Task<Result<T>> CompleteStructuredAsync<T>(
        string prompt,
        string? systemPrompt = null,
        CancellationToken cancellationToken = default) where T : class;

    /// <summary>Generates a dense vector embedding using the configured <see cref="Microsoft.Extensions.AI.IEmbeddingGenerator{TInput, TEmbedding}"/>.</summary>
    Task<Result<ReadOnlyMemory<float>>> EmbedAsync(
        string text,
        CancellationToken cancellationToken = default);
}
