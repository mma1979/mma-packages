namespace Mma.AspNetCore.Infrastructure.Extensions;

public static class WebApplicationExtensions
{
    public static WebApplication UseOpenApiDevelopment(this WebApplication app, bool isNotProduction, string documentName = "v1")
    {
        if (isNotProduction)
        {
            app.UseDeveloperExceptionPage();
            app.MapOpenApi();
            app.UseScalar(c =>
            {
                c.UseSpecUrl($"/openapi/{documentName}.json");
                c.RoutePrefix = string.Empty;
                c.UseTheme(Theme.BluePlanet);
            });
        }
        return app;
    }

    public static IApplicationBuilder UseDevelopment(this IApplicationBuilder app, bool isNotProduction)
    {
        if (isNotProduction)
        {
            if (app is WebApplication webApp)
            {
                return webApp.UseOpenApiDevelopment(isNotProduction);
            }

            app.UseDeveloperExceptionPage();
            app.UseScalar(c =>
            {
                c.UseSpecUrl("/openapi/v1.json");
                c.RoutePrefix = string.Empty;
                c.UseTheme(Theme.BluePlanet);
            });
        }
        return app;
    }

    public static IApplicationBuilder UseCorsPolicy(this IApplicationBuilder app, string allowedHosts, IWebHostEnvironment env)
    {
        var origins = (allowedHosts ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        app.UseCors(opt =>
            opt.AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials()
                .SetIsOriginAllowed(origin =>
                {
                    if (string.IsNullOrWhiteSpace(origin)) return false;

                    if (env.IsDevelopment() && Uri.TryCreate(origin, UriKind.Absolute, out var devUri)
                        && (devUri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
                            || devUri.Host.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase)))
                    {
                        return true;
                    }

                    return origins.Any(x => x.CompareUrls(origin));
                }));
        return app;
    }

    public static IApplicationBuilder UseRemoveHeaders(this IApplicationBuilder app, params string[] headers)
    {
        app.Use(async (ctx, next) =>
        {
            ctx.Response.OnStarting(() =>
            {
                foreach (var header in headers)
                {
                    ctx.Response.Headers.Remove(header);
                }

                ctx.Response.Headers.TryAdd("X-Content-Type-Options", "nosniff");
                ctx.Response.Headers.TryAdd("X-Frame-Options", "DENY");
                ctx.Response.Headers.TryAdd("Referrer-Policy", "no-referrer");
                return Task.CompletedTask;
            });

            await next();
        });
        return app;
    }

    public static async Task ApplyMigrationsAsync(this WebApplication app)
    {
        if (!app.Configuration.GetValue<bool>("Database:AutoMigrate"))
        {
            return;
        }

        using var scope = app.Services.CreateScope();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DatabaseMigrations");

        try
        {
            var authDb = scope.ServiceProvider.GetRequiredService<AuthenticationDbContext>();
            await authDb.Database.MigrateAsync();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "An error occurred while migrating AuthenticationDbContext.");
        }

        try
        {
            var appDb = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await appDb.Database.MigrateAsync();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "An error occurred while migrating ApplicationDbContext.");
        }
    }

    public static IApplicationBuilder UseMapRoutes(this WebApplication app, params string[] headers)
    {
        app.MapControllers();
        app.MapRazorPages();
        app.MapHealthChecks("/health", new HealthCheckOptions
        {
            ResultStatusCodes =
                {
                    [HealthStatus.Healthy] = StatusCodes.Status200OK,
                    [HealthStatus.Degraded] = StatusCodes.Status200OK,
                    [HealthStatus.Unhealthy] = StatusCodes.Status503ServiceUnavailable,
                },
            Predicate = _ => true,
            ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse
        });
        return app;
    }

    public static IApplicationBuilder UseSecuredHangfireDashboard(this IApplicationBuilder app, IConfiguration configuration)
    {
        var endpoint = configuration.GetValue<string>("HangFireDashboard:Endpoint");
        var username = configuration.GetValue<string>("HangFireDashboard:Username");
        var password = configuration.GetValue<string>("HangFireDashboard:Password");
        var requireSsl = configuration.GetValue<bool>("HangFireDashboard:RequireSsl");
        app.UseHangfireDashboard(endpoint, new DashboardOptions
        {
            Authorization = [ new BasicAuthAuthorizationFilter(new BasicAuthAuthorizationFilterOptions
        {
            RequireSsl = requireSsl,
            SslRedirect = requireSsl,
            LoginCaseSensitive = true,
            Users =
            [
                new BasicAuthAuthorizationUser
                {
                    Login = username,
                    PasswordClear =  password
                }
            ]
         })]
        });

        return app;
    }


}
