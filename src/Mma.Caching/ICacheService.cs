namespace Mma.Caching
{
    /// <summary>
    /// Cache abstraction implemented by <see cref="MemoryCacheService"/> and <see cref="RedisCacheService"/>.
    /// </summary>
    public interface ICacheService
    {
        /// <summary>Gets a cached item by key, or default if missing.</summary>
        T Get<T>(string key);
        /// <summary>Stores a value in cache using default expiration.</summary>
        T Set<T>(string key, T value);
        /// <summary>Stores a value in cache with an explicit relative expiration.</summary>
        T Set<T>(string key, T value, TimeSpan expiration);
        /// <summary>Removes a single cache entry by key.</summary>
        void Remove(string key);
        /// <summary>Clears all entries in the cache.</summary>
        void Clear();
        /// <summary>Removes all cache entries whose keys match the given pattern.</summary>
        void Clear(string pattern);
    }

}
