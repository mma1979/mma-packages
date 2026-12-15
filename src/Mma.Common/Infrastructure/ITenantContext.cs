namespace Mma.Common.Infrastructure;

/// <summary>
/// Provides the current tenant identifier for multi-tenant isolation across EF Core, caching, and AI/RAG stores.
/// </summary>
public interface ITenantContext
{
    /// <summary>Current tenant identifier, or null when running in host/global scope.</summary>
    string? TenantId { get; }

    /// <summary>True when a non-empty tenant identifier is active.</summary>
    bool HasTenant => !string.IsNullOrWhiteSpace(TenantId);
}

/// <summary>
/// AsyncLocal-backed <see cref="ITenantContext"/> suitable for HTTP requests, background workers, and tests.
/// </summary>
public sealed class AmbientTenantContext : ITenantContext
{
    private static readonly AsyncLocal<string?> CurrentTenant = new();

    public string? TenantId => CurrentTenant.Value;

    /// <summary>Opens a scoped tenant context that restores the previous tenant on dispose.</summary>
    public static IDisposable BeginScope(string? tenantId)
    {
        var previous = CurrentTenant.Value;
        CurrentTenant.Value = string.IsNullOrWhiteSpace(tenantId) ? null : tenantId.Trim();
        return new ScopeReset(previous);
    }

    private sealed class ScopeReset(string? previous) : IDisposable
    {
        public void Dispose() => CurrentTenant.Value = previous;
    }
}
