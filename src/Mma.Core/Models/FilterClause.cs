namespace Mma.Core.Models;

public sealed record FilterClause(
    string Field,
    string Operator,
    string? Value);
