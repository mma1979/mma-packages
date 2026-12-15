using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Mma.AI;

/// <summary>
/// Dependency injection extensions for <see cref="IMmaAiService"/> and OpenTelemetry-instrumented <see cref="Microsoft.Extensions.AI"/> pipelines.
/// </summary>
public static class MmaAiServiceCollectionExtensions
{
    /// <summary>Registers <see cref="IMmaAiService"/> and <see cref="MmaAiOptions"/>.</summary>
    public static IServiceCollection AddMmaAi(
        this IServiceCollection services,
        Action<MmaAiOptions>? configure = null)
    {
        if (configure is not null)
        {
            services.Configure(configure);
        }
        else
        {
            services.AddOptions<MmaAiOptions>();
        }

        services.TryAddScoped<IMmaAiService, MmaAiService>();
        services.TryAddSingleton<IMmaVectorSearchStore, InMemoryVectorSearchStore>();
        return services;
    }

    /// <summary>
    /// Registers an <see cref="IChatClient"/> wrapped with OpenTelemetry GenAI instrumentation (respecting <see cref="MmaAiOptions.EnableSensitiveDataLogging"/>).
    /// </summary>
    public static IServiceCollection AddMmaChatClient(
        this IServiceCollection services,
        IChatClient innerClient,
        Action<MmaAiOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(innerClient);

        var opts = new MmaAiOptions();
        configure?.Invoke(opts);
        services.AddMmaAi(configure);

        var builder = services.AddChatClient(innerClient);
        if (opts.EnableOpenTelemetry)
        {
            builder.UseOpenTelemetry(
                sourceName: opts.TelemetrySourceName,
                configure: otel => otel.EnableSensitiveData = opts.EnableSensitiveDataLogging);
        }

        return services;
    }

    /// <summary>
    /// Registers an <see cref="IEmbeddingGenerator{TInput, TEmbedding}"/> wrapped with OpenTelemetry GenAI instrumentation.
    /// </summary>
    public static IServiceCollection AddMmaEmbeddingGenerator(
        this IServiceCollection services,
        IEmbeddingGenerator<string, Embedding<float>> innerGenerator,
        Action<MmaAiOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(innerGenerator);

        var opts = new MmaAiOptions();
        configure?.Invoke(opts);
        services.AddMmaAi(configure);

        var builder = services.AddEmbeddingGenerator(innerGenerator);
        if (opts.EnableOpenTelemetry)
        {
            builder.UseOpenTelemetry(
                sourceName: opts.TelemetrySourceName,
                configure: otel => otel.EnableSensitiveData = opts.EnableSensitiveDataLogging);
        }

        return services;
    }
}
