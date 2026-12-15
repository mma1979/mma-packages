using Microsoft.IdentityModel.JsonWebTokens;

namespace Mma.AspNetCore.Infrastructure.Middlewares;

public class JwtAuthenticationMiddleware
{
    private readonly RequestDelegate _next;
    private readonly TokenValidationParameters tokenValidationParameters;
    private readonly IConfiguration _configuration;
    public JwtAuthenticationMiddleware(RequestDelegate next, TokenValidationParameters tokenValidationParameters, IConfiguration configuration)
    {
        _next = next;
        this.tokenValidationParameters = tokenValidationParameters;
        _configuration = configuration;
    }

    public async Task Invoke(HttpContext context)
    {
        if (IsAllowedPath(context) || HttpMethods.IsOptions(context.Request.Method))
        {
            await _next(context);
            return;
        }

        var authHeader = context.Request.Headers["Authorization"].ToString();

        var splits = authHeader.Split(' ');
        if (splits.Length < 2)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsJsonAsync(new { IsSuccess = false, StatusCode = 401, Messages = new[] { "Invalid_Token_Type" } });
            return;
        }
        var token = splits[1];
        if (!await IsTokenAlive(token, context))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsJsonAsync(new { IsSuccess = false, StatusCode = 401, Messages = new[] { "Invalid_Session" } });
            return;
        }
        // Use JsonWebTokenHandler for JWE validation
        var tokenHandler = new JsonWebTokenHandler();

        TokenValidationResult validationResult = null;
        try
        {
            validationResult = await tokenHandler.ValidateTokenAsync(token, tokenValidationParameters);

            if (validationResult == null || !validationResult.IsValid)
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                context.Response.ContentType = "application/json";
                await context.Response.WriteAsJsonAsync(new { IsSuccess = false, StatusCode = 401, Messages = new[] { "Invalid_Token" } });
                return;
            }


        }
        catch (Exception)
        {

            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsJsonAsync(new { IsSuccess = false, StatusCode = 401, Messages = new[] { "Invalid_Token" } });
            return;
        }

        var claimsIdentity = validationResult?.ClaimsIdentity;

        var expClaim = claimsIdentity.Claims.Where(c => c.Type == "exp").FirstOrDefault()?.Value;
        var exp = long.Parse(expClaim ?? "0");
        var now = (long)DateTime.UtcNow.Subtract(new DateTime(1970, 1, 1)).TotalSeconds;

        if (exp <= now)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsJsonAsync(new { IsSuccess = false, StatusCode = 401, Messages = new[] { "Expired_Token" } });
            return;
        }

        var roles = claimsIdentity.Claims
        .Where(c => c.Type == ClaimTypes.Role)
        .Select(e => e.Value)
        .ToList();

        if (!roles.Any())
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsJsonAsync(new { IsSuccess = false, StatusCode = 401, Messages = new[] { "No_Roles" } });
            return;
        }

        var identity = new ClaimsPrincipal(claimsIdentity);
        context.User = identity;
        await _next(context);
    }

    private async Task<bool> IsTokenAlive(string token, HttpContext context)
    {
        var cacheService = context.RequestServices.GetRequiredService<ICacheService>();
        var tokenSha256 = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(token)));
        var legacyTokenHash = token.ToUniqueNumericValue().ToString();
        var cacheKey = $"TokenAlive:{tokenSha256}";

        var cachedResult = cacheService.Get<bool?>(cacheKey);
        if (cachedResult.HasValue)
        {
            return cachedResult.Value;
        }

        try
        {
            var connectionStr = _configuration.GetConnectionString("AuthenticationConnection")
                ?? _configuration.GetConnectionString("DefaultConnection");
            await using var connection = new SqlConnection(connectionStr);
            if (connection.State != System.Data.ConnectionState.Open)
                await connection.OpenAsync(context.RequestAborted);

            const string query = "SELECT COUNT(1) FROM AppUserTokens WHERE Name = @Name AND Token = @Token AND Value = @Value";
            var count = await connection.ExecuteScalarAsync<int>(query, new { Name = TokenTypes.LOGIN_TOKEN, Token = legacyTokenHash, Value = token });

            var isAlive = count > 0;
            cacheService.Set(cacheKey, (bool?)isAlive, TimeSpan.FromMinutes(15));

            return isAlive;
        }
        catch (Exception ex)
        {
            // Never log raw bearer tokens
            Log.Error(ex, "Token liveness verification failed for {Path}", context.Request.Path);
            return false;
        }
    }

    private static bool IsAllowedPath(HttpContext context)
    {
        var endpoint = context.GetEndpoint();
        if (endpoint?.Metadata?.GetMetadata<IAllowAnonymous>() != null)
        {
            return true;
        }

        var path = context.Request.Path;
        return path.StartsWithSegments("/swagger", StringComparison.OrdinalIgnoreCase)
            || path.StartsWithSegments("/openapi", StringComparison.OrdinalIgnoreCase)
            || path.StartsWithSegments("/scalar", StringComparison.OrdinalIgnoreCase)
            || path.StartsWithSegments("/api-docs", StringComparison.OrdinalIgnoreCase)
            || path.StartsWithSegments("/health", StringComparison.OrdinalIgnoreCase)
            || path.Equals("/robots.txt", StringComparison.OrdinalIgnoreCase)
            || path.Equals("/favicon.ico", StringComparison.OrdinalIgnoreCase);
    }
}
