namespace Mma.Common.Infrastructure;

/// <summary>
/// Host-agnostic current-user abstraction usable by EF Core interceptors, background workers, and MCP servers without ASP.NET Core coupling.
/// </summary>
public interface ICurrentUserProvider
{
    Guid? UserId { get; }
    string? UserName { get; }
    bool IsAuthenticated => UserId.HasValue;
}
