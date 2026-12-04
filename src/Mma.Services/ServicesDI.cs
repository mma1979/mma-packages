namespace Mma.Services;

public static class ServicesDI
{
    public static IServiceCollection AddMmaApplicationServices(this IServiceCollection services)
    {
        services.AddMemoryCache();
        services.AddRedisCacheService();
        services.AddSingleton<PasswordHasher>();
        services.AddRestHelper();

        services.AddTransient<LocalizationService>();
        services.AddTransient<AccountService>();
        services.AddScoped<FeatureService>();
        services.AddScoped<PermissionService>();
        services.AddScoped<UserService>();
        services.AddScoped<RoleService>();
        services.AddScoped<AccessControlService>();
        services.AddTransient<UserProfileService>();
        services.AddTransient<AttachmentsService>();
        services.AddTransient<MinioService>();
        services.AddTransient<IEmailService, ResendService>();
        services.AddTransient<ISmsService, WhatsAppService>();
        services.AddSingleton<PermissionAuditService>();
        services.AddHostedService<PermissionAuditBackgroundService>();

        return services;
    }

    public static WebApplicationBuilder AddApplicationServices(this WebApplicationBuilder builder)
    {
        builder.Services.AddMmaApplicationServices();
        return builder;
    }
}
