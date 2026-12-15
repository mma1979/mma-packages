using System.Text.Json;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using Mma.Common;
using Mma.Common.Infrastructure;

namespace Mma.AI;

/// <summary>
/// Default implementation of <see cref="IMmaAiService"/> backed by <see cref="IChatClient"/> and <see cref="IEmbeddingGenerator{TInput, TEmbedding}"/>.
/// </summary>
public sealed class MmaAiService(
    IOptions<MmaAiOptions> options,
    IChatClient? chatClient = null,
    IEmbeddingGenerator<string, Embedding<float>>? embeddingGenerator = null) : IMmaAiService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly MmaAiOptions _options = options.Value;

    public async Task<Result<string>> CompleteAsync(
        string prompt,
        string? systemPrompt = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(prompt))
        {
            return Result.Failure<string>(Error.Problem("AI.EmptyPrompt", "Prompt must not be empty."));
        }

        if (chatClient is null)
        {
            return Result.Failure<string>(Error.Problem("AI.ChatClientNotConfigured", "No IChatClient is registered in DI. Call AddMmaChatClient() or register an IChatClient implementation."));
        }

        var messages = BuildMessages(prompt, systemPrompt);
        var response = await chatClient.GetResponseAsync(messages, BuildChatOptions(), cancellationToken).ConfigureAwait(false);
        var text = response.Text;

        if (string.IsNullOrWhiteSpace(text))
        {
            return Result.Failure<string>(Error.Failure("AI.EmptyResponse", "The AI provider returned an empty completion."));
        }

        return Result.Success(text);
    }

    public async Task<Result<T>> CompleteStructuredAsync<T>(
        string prompt,
        string? systemPrompt = null,
        CancellationToken cancellationToken = default) where T : class
    {
        if (string.IsNullOrWhiteSpace(prompt))
        {
            return Result.Failure<T>(Error.Problem("AI.EmptyPrompt", "Prompt must not be empty."));
        }

        if (chatClient is null)
        {
            return Result.Failure<T>(Error.Problem("AI.ChatClientNotConfigured", "No IChatClient is registered in DI. Call AddMmaChatClient() or register an IChatClient implementation."));
        }

        var messages = BuildMessages(prompt, systemPrompt);
        var chatOptions = BuildChatOptions();
        chatOptions.ResponseFormat = ChatResponseFormat.ForJsonSchema<T>();

        var response = await chatClient.GetResponseAsync(messages, chatOptions, cancellationToken).ConfigureAwait(false);
        var raw = response.Text;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return Result.Failure<T>(Error.Failure("AI.EmptyResponse", "The AI provider returned an empty structured response."));
        }

        try
        {
            var parsed = JsonSerializer.Deserialize<T>(raw, JsonOptions);
            if (parsed is null)
            {
                return Result.Failure<T>(Error.Problem("AI.InvalidStructuredOutput", $"Failed to deserialize response into {typeof(T).Name}."));
            }

            return Result.Success(parsed);
        }
        catch (JsonException ex)
        {
            return Result.Failure<T>(Error.Problem("AI.InvalidStructuredOutput", $"Response was not valid JSON for {typeof(T).Name}: {ex.Message}"));
        }
    }

    public async Task<Result<ReadOnlyMemory<float>>> EmbedAsync(
        string text,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return Result.Failure<ReadOnlyMemory<float>>(Error.Problem("AI.EmptyInput", "Embedding input text must not be empty."));
        }

        if (embeddingGenerator is null)
        {
            return Result.Failure<ReadOnlyMemory<float>>(Error.Problem("AI.EmbeddingGeneratorNotConfigured", "No IEmbeddingGenerator<string, Embedding<float>> is registered in DI."));
        }

        var embedding = await embeddingGenerator.GenerateAsync(text, cancellationToken: cancellationToken).ConfigureAwait(false);
        return Result.Success(embedding.Vector);
    }

    private static List<ChatMessage> BuildMessages(string prompt, string? systemPrompt)
    {
        var messages = new List<ChatMessage>(2);
        if (!string.IsNullOrWhiteSpace(systemPrompt))
        {
            messages.Add(new ChatMessage(ChatRole.System, systemPrompt));
        }

        messages.Add(new ChatMessage(ChatRole.User, prompt));
        return messages;
    }

    private ChatOptions BuildChatOptions() => new()
    {
        ModelId = _options.ModelId,
        Temperature = _options.Temperature,
        MaxOutputTokens = _options.MaxOutputTokens
    };
}
