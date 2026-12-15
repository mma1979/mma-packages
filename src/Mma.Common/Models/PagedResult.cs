namespace Mma.Common.Models;

public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int Total,
    int PageNumber,
    int PageSize);
