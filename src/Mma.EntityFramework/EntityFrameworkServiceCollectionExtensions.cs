namespace Mma.EntityFramework;

public static class EntityFrameworkServiceCollectionExtensions
{
    public static IServiceCollection AddMmaEntityFrameworkInterceptors(this IServiceCollection services)
    {
        services.AddSingleton<CurrentUserService>();
        services.AddSingleton<SoftDeleteInterceptor>();
        services.AddSingleton<AuditUpdateInterceptor>();
        services.AddSingleton<AuditCreateInterceptor>();
        return services;
    }
}
