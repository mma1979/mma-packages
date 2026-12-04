namespace Mma.Common.Infrastructure;

/// <summary>
/// Mapper-agnostic object mapping abstraction implemented by Mma.Mapping.AutoMapper or Mma.Mapping.Mapster.
/// </summary>
public interface IObjectMapper
{
    TDestination Map<TDestination>(object source);
    TDestination Map<TSource, TDestination>(TSource source);
    TDestination Map<TSource, TDestination>(TSource source, TDestination destination);
}
