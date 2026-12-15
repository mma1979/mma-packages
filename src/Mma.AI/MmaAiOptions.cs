namespace Mma.AI;

/// <summary>
/// Configuration options for <see cref="IMmaAiService"/> and Microsoft.Extensions.AI middleware pipelines.
/// </summary>
public sealed class MmaAiOptions
{
    /// <summary>Optional default model identifier passed in <see cref="Microsoft.Extensions.AI.ChatOptions"/>.</summary>
    public string? ModelId { get; set; }

    /// <summary>Optional sampling temperature.</summary>
    public float? Temperature { get; set; }

    /// <summary>Optional maximum output token cap.</summary>
    public int? MaxOutputTokens { get; set; }

    /// <summary>Enables OpenTelemetry GenAI instrumentation on chat and embedding pipelines (default: true).</summary>
    public bool EnableOpenTelemetry { get; set; } = true;

    /// <summary>
    /// When false (default), prompts and completions are NOT emitted to OpenTelemetry spans to protect PII/secrets.
    /// </summary>
    public bool EnableSensitiveDataLogging { get; set; } = false;

    /// <summary>Optional OpenTelemetry source name for GenAI spans (default: "Mma.AI").</summary>
    public string TelemetrySourceName { get; set; } = "Mma.AI";
}
