# Mma.AI

Provider-agnostic AI/LLM, structured JSON outputs, embeddings, and OpenTelemetry GenAI instrumentation built on `Microsoft.Extensions.AI` (`11.1.0`) for `.NET 11` MMA solutions.

## Quick Start

```csharp
builder.Services.AddMmaChatClient(myChatClient, opts =>
{
    opts.ModelId = "gpt-5-mini";
    opts.EnableOpenTelemetry = true;
    opts.EnableSensitiveDataLogging = false; // fail-closed privacy default
});

builder.Services.AddMmaAi();
```

Inject `IMmaAiService` and call `CompleteAsync`, `CompleteStructuredAsync<T>`, or `EmbedAsync`, all returning `Result<T>`.
