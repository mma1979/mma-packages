namespace Mma.AspNetCore.Infrastructure.Middlewares;

[Obsolete("Use app.ApplyMigrationsAsync() at startup instead of migrating inside the HTTP request pipeline.")]
public class DatabaseMigrationsMiddleware
{
    private static int _migrated;
    private readonly RequestDelegate _next;
    private readonly ILogger<DatabaseMigrationsMiddleware> _logger;

    public DatabaseMigrationsMiddleware(RequestDelegate next,
        ILogger<DatabaseMigrationsMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context,
        AuthenticationDbContext _authenticationDbContext,
        ApplicationDbContext _applicationDbContext)
    {
        if (Interlocked.CompareExchange(ref _migrated, 1, 0) == 0)
        {
            try
            {
                await _authenticationDbContext.Database.MigrateAsync(context.RequestAborted);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "An error occurred while migrating the authenticationDb database.");
            }

            try
            {
                await _applicationDbContext.Database.MigrateAsync(context.RequestAborted);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "An error occurred while migrating the applicationDb database.");
            }
        }

        await _next(context);
    }
}
