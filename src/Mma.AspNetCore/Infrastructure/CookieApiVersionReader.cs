namespace Mma.AspNetCore.Infrastructure;

public sealed class CookieApiVersionReader : IApiVersionReader
{
    private readonly string _cookieName;

    public CookieApiVersionReader(string cookieName) => _cookieName = cookieName;

    public IReadOnlyList<string> Read(HttpRequest request)
    {
        if (request?.Cookies != null && request.Cookies.TryGetValue(_cookieName, out var value) && !string.IsNullOrEmpty(value))
        {
            return new List<string> { value };
        }

        return [];
    }

    public void AddParameters(IApiVersionParameterDescriptionContext context)
    {
        // No parameters to add for cookie reader. Keep empty to satisfy interface.
    }
}

