using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Mma.AI;
using Mma.Common;
using Mma.Common.Infrastructure;
using NUnit.Framework;

namespace Mma.Packages.Tests;

[TestFixture]
public class MmaAiTests
{
    private sealed record OrderSummary(string OrderNumber, decimal Total);

    [Test]
    public async Task CompleteAsync_And_CompleteStructuredAsync_Return_Success_With_FakeChatClient()
    {
        var fakeChat = new FakeChatClient("""{"orderNumber":"ORD-42","total":199.50}""");
        var services = new ServiceCollection();
        services.AddMmaChatClient(fakeChat, opts =>
        {
            opts.ModelId = "test-model";
            opts.EnableOpenTelemetry = true;
            opts.EnableSensitiveDataLogging = false;
        });

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var ai = scope.ServiceProvider.GetRequiredService<IMmaAiService>();

        var textResult = await ai.CompleteAsync("Summarize order 42", "You are concise.");
        Assert.That(textResult.IsSuccess, Is.True);
        Assert.That(textResult.Value, Does.Contain("ORD-42"));

        var structured = await ai.CompleteStructuredAsync<OrderSummary>("Extract order 42");
        Assert.That(structured.IsSuccess, Is.True);
        Assert.That(structured.Value.OrderNumber, Is.EqualTo("ORD-42"));
        Assert.That(structured.Value.Total, Is.EqualTo(199.50m));
    }

    [Test]
    public async Task CompleteStructuredAsync_Returns_Problem_On_Invalid_Json()
    {
        var fakeChat = new FakeChatClient("not valid json");
        var services = new ServiceCollection();
        services.AddMmaChatClient(fakeChat);

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var ai = scope.ServiceProvider.GetRequiredService<IMmaAiService>();

        var result = await ai.CompleteStructuredAsync<OrderSummary>("Extract");
        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error.Type, Is.EqualTo(ErrorType.Problem));
        Assert.That(result.Error.Code, Is.EqualTo("AI.InvalidStructuredOutput"));
    }

    [Test]
    public async Task EmbedAsync_Returns_Vector_And_Fails_Cleanly_When_Unconfigured()
    {
        var unconfigured = new ServiceCollection().AddMmaAi().BuildServiceProvider();
        var unconfiguredAi = unconfigured.CreateScope().ServiceProvider.GetRequiredService<IMmaAiService>();
        var missing = await unconfiguredAi.EmbedAsync("hello");
        Assert.That(missing.IsFailure, Is.True);
        Assert.That(missing.Error.Code, Is.EqualTo("AI.EmbeddingGeneratorNotConfigured"));

        var services = new ServiceCollection();
        services.AddMmaEmbeddingGenerator(new FakeEmbeddingGenerator([0.1f, 0.2f, 0.3f]));
        using var provider = services.BuildServiceProvider();
        var ai = provider.CreateScope().ServiceProvider.GetRequiredService<IMmaAiService>();

        var embedded = await ai.EmbedAsync("modern architecture");
        Assert.That(embedded.IsSuccess, Is.True);
        Assert.That(embedded.Value.ToArray(), Is.EqualTo(new[] { 0.1f, 0.2f, 0.3f }));
    }

    [Test]
    public async Task VectorSearchStore_Enforces_Strict_Tenant_Isolation_And_Cosine_Ranking()
    {
        var store = new InMemoryVectorSearchStore();
        await store.UpsertAsync(new MmaVectorDocument
        {
            Id = "doc-a1",
            TenantId = "tenant-a",
            Content = "Tenant A invoice policy",
            Embedding = new float[] { 1f, 0f, 0f }
        });
        await store.UpsertAsync(new MmaVectorDocument
        {
            Id = "doc-b1",
            TenantId = "tenant-b",
            Content = "Tenant B secret roadmap",
            Embedding = new float[] { 1f, 0f, 0f }
        });

        using (AmbientTenantContext.BeginScope("tenant-a"))
        {
            ITenantContext tenantCtx = new AmbientTenantContext();
            Assert.That(tenantCtx.HasTenant, Is.True);
            var hits = await store.SearchAsync(new float[] { 1f, 0f, 0f }, topK: 5, tenantId: tenantCtx.TenantId);
            Assert.That(hits.Count, Is.EqualTo(1));
            Assert.That(hits[0].Document.Id, Is.EqualTo("doc-a1"));
            Assert.That(hits[0].Score, Is.EqualTo(1.0).Within(1e-6));
        }

        Assert.That(new AmbientTenantContext().TenantId, Is.Null);
    }

    private sealed class FakeChatClient(string reply) : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, reply)));

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.CompletedTask;
            yield return new ChatResponseUpdate(ChatRole.Assistant, reply);
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;
        public void Dispose() { }
    }

    private sealed class FakeEmbeddingGenerator(float[] vector) : IEmbeddingGenerator<string, Embedding<float>>
    {
        public Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
            IEnumerable<string> values,
            EmbeddingGenerationOptions? options = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new GeneratedEmbeddings<Embedding<float>>(
                values.Select(_ => new Embedding<float>(vector)).ToList()));

        public object? GetService(Type serviceType, object? serviceKey = null) => null;
        public void Dispose() { }
    }
}
