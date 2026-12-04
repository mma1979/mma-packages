using AutoMapper;
using Mma.Common.Infrastructure;

namespace Mma.Mapping.AutoMapper;

public sealed class AutoMapperObjectMapper(IMapper mapper) : IObjectMapper
{
    public TDestination Map<TDestination>(object source) => mapper.Map<TDestination>(source);

    public TDestination Map<TSource, TDestination>(TSource source) => mapper.Map<TSource, TDestination>(source);

    public TDestination Map<TSource, TDestination>(TSource source, TDestination destination) =>
        mapper.Map(source, destination);
}
