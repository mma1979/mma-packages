namespace Mma.AspNetCore.Infrastructure;

/// <summary>
/// Maps failed <see cref="Result"/> instances to RFC 9457 ProblemDetails HTTP responses.
/// </summary>
public class CustomResults
{
    public static IResult Problem(Result result)
    {
        if (result.IsSuccess)
        {
            throw new InvalidOperationException();
        }

        return Results.Problem(
            title: GetTitle(result.Error),
            detail: GetDetail(result.Error),
            type: GetType(result.Error.Type),
            statusCode: GetStatusCode(result.Error.Type),
            extensions: GetErrors(result));

        static string GetTitle(Error error) =>
            error.Type switch
            {
                ErrorType.Validation => error.Code,
                ErrorType.Problem => error.Code,
                ErrorType.NotFound => error.Code,
                ErrorType.Conflict => error.Code,
                ErrorType.Unauthorized => error.Code,
                ErrorType.Forbidden => error.Code,
                ErrorType.TooManyRequests => error.Code,
                _ => "Server failure"
            };

        static string GetDetail(Error error) =>
            error.Type switch
            {
                ErrorType.Validation => error.Description,
                ErrorType.Problem => error.Description,
                ErrorType.NotFound => error.Description,
                ErrorType.Conflict => error.Description,
                ErrorType.Unauthorized => error.Description,
                ErrorType.Forbidden => error.Description,
                ErrorType.TooManyRequests => error.Description,
                _ => "An unexpected error occurred"
            };

        static string GetType(ErrorType errorType) =>
            errorType switch
            {
                ErrorType.Validation => "https://datatracker.ietf.org/doc/html/rfc9110#section-15.5.1",
                ErrorType.Problem => "https://datatracker.ietf.org/doc/html/rfc9110#section-15.5.1",
                ErrorType.Unauthorized => "https://datatracker.ietf.org/doc/html/rfc9110#section-15.5.2",
                ErrorType.Forbidden => "https://datatracker.ietf.org/doc/html/rfc9110#section-15.5.4",
                ErrorType.NotFound => "https://datatracker.ietf.org/doc/html/rfc9110#section-15.5.5",
                ErrorType.Conflict => "https://datatracker.ietf.org/doc/html/rfc9110#section-15.5.10",
                ErrorType.TooManyRequests => "https://datatracker.ietf.org/doc/html/rfc6585#section-4",
                _ => "https://datatracker.ietf.org/doc/html/rfc9110#section-15.6.1"
            };

        static int GetStatusCode(ErrorType errorType) =>
            errorType switch
            {
                ErrorType.Validation => StatusCodes.Status400BadRequest,
                ErrorType.Problem => StatusCodes.Status400BadRequest,
                ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
                ErrorType.Forbidden => StatusCodes.Status403Forbidden,
                ErrorType.NotFound => StatusCodes.Status404NotFound,
                ErrorType.Conflict => StatusCodes.Status409Conflict,
                ErrorType.TooManyRequests => StatusCodes.Status429TooManyRequests,
                _ => StatusCodes.Status500InternalServerError
            };

        static Dictionary<string, object> GetErrors(Result result)
        {
            if (result.Error is not ValidationError validationError)
            {
                return null;
            }

            return new Dictionary<string, object>
            {
                { "errors", validationError.Errors }
            };
        }
    }
}
