
namespace Mma.Common;

/// <summary>
/// Categorizes domain and application errors for RFC 9457 ProblemDetails HTTP status mapping.
/// </summary>
public enum ErrorType
{
    Failure = 0,
    Validation = 1,
    Problem = 2,
    NotFound = 3,
    Conflict = 4,
    Unauthorized = 5,
    Forbidden = 6,
    TooManyRequests = 7
}

