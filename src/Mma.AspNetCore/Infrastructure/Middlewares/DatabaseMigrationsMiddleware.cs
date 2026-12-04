namespace Mma.AspNetCore.Infrastructure.Middlewares;

public class DatabaseMigrationsMiddleware
{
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




        try
        {
            await _authenticationDbContext.Database.EnsureCreatedAsync();
            await _authenticationDbContext.Database.MigrateAsync();
        }
        catch (Exception ex)
        {

            _logger.LogError(ex, "An error occurred while migrating the authenticationDb database.");

        }

        try
        {
            await _applicationDbContext.Database.EnsureCreatedAsync();
            await _applicationDbContext.Database.MigrateAsync();
        }
        catch (Exception ex)
        {

            _logger.LogError(ex, "An error occurred while migrating the applicationDb database.");

        }

        await _next(context);
    }
}
