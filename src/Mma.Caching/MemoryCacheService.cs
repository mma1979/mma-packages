using System.Collections.Concurrent;

namespace Mma.Caching
{
    public class MemoryCacheService : ICacheService
    {

        private readonly IMemoryCache _cache;
        private readonly ConcurrentDictionary<string, byte> _keys = new(StringComparer.Ordinal);

        public MemoryCacheService(IMemoryCache cache)
        {
            _cache = cache;
        }

        public T Get<T>(string key)
        {
            var value = _cache.Get<T>(key);

            if (value == null)
            {
                return default;
            }

            return value;
        }

        public T Set<T>(string key, T value)
        {
            var options = new MemoryCacheEntryOptions();
            options.RegisterPostEvictionCallback((evictedKey, _, _, _) =>
            {
                if (evictedKey is string k)
                {
                    _keys.TryRemove(k, out _);
                }
            });

            _cache.Set(key, value, options);
            _keys.TryAdd(key, 0);

            return value;
        }

        public T Set<T>(string key, T value, TimeSpan expiration)
        {
            var options = new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = expiration
            };
            options.RegisterPostEvictionCallback((evictedKey, _, _, _) =>
            {
                if (evictedKey is string k)
                {
                    _keys.TryRemove(k, out _);
                }
            });

            _cache.Set(key, value, options);
            _keys.TryAdd(key, 0);
            return value;
        }

        public void Remove(string key)
        {
            _cache.Remove(key);
            _keys.TryRemove(key, out _);
        }

        public void Clear()
        {
            if (_cache != null && _cache is MemoryCache memCache)
            {
                memCache.Compact(1.0);
            }
            _keys.Clear();
        }

        public void Clear(string pattern)
        {
            if (string.IsNullOrEmpty(pattern))
            {
                Clear();
                return;
            }

            foreach (var key in _keys.Keys)
            {
                if (key.Contains(pattern, StringComparison.Ordinal))
                {
                    _cache.Remove(key);
                    _keys.TryRemove(key, out _);
                }
            }
        }
    }

    public static class MemoryChacheExtensions
    {
        public static IServiceCollection AddMemoryCacheService(this IServiceCollection serviceCollection, Action<ICacheService> optionsAction = null, ServiceLifetime contextLifetime = ServiceLifetime.Singleton, ServiceLifetime optionsLifetime = ServiceLifetime.Singleton)
        {
            serviceCollection.AddMemoryCache();

            serviceCollection.TryAdd(
                new ServiceDescriptor(
                    typeof(ICacheService),
                    provider =>
                    {
                        var srv = new MemoryCacheService(provider.GetRequiredService<IMemoryCache>());
                        optionsAction?.Invoke(srv);
                        return srv;
                    },
                    optionsLifetime));

            return serviceCollection;
        }
    }
}
