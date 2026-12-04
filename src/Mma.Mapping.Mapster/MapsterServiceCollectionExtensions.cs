using System.Reflection;
using Mapster;
using MapsterMapper;
using Microsoft.Extensions.DependencyInjection;
using Mma.Common.Infrastructure;

namespace Mma.Mapping.Mapster;

public static class MapsterServiceCollectionExtensions
{
    public static IServiceCollection AddMmaMapster(
        this IServiceCollection services,
        params Assembly[] additionalAssembliesToScan)
    {
        var config = TypeAdapterConfig.GlobalSettings;
        config.Scan(typeof(MmaMapsterConfig).Assembly);
        if (additionalAssembliesToScan.Length > 0)
        {
            config.Scan(additionalAssembliesToScan);
        }

        services.AddSingleton(config);
        services.AddScoped<IMapper>(sp => new Mapper(sp.GetRequiredService<TypeAdapterConfig>()));
        services.AddScoped<IObjectMapper, MapsterObjectMapper>();
        return services;
    }
}
