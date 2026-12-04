using AutoMapper;
using Microsoft.Extensions.DependencyInjection;
using Mma.Common.Infrastructure;

namespace Mma.Mapping.AutoMapper;

public static class AutoMapperServiceCollectionExtensions
{
    public static IServiceCollection AddMmaAutoMapper(
        this IServiceCollection services,
        Action<IMapperConfigurationExpression>? configure = null)
    {
        services.AddAutoMapper(opt =>
        {
            opt.AddProfile<MmaMappingProfile>();
            configure?.Invoke(opt);
        });
        services.AddScoped<IObjectMapper, AutoMapperObjectMapper>();
        return services;
    }
}
