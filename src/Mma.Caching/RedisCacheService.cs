using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Newtonsoft.Json;

namespace Mma.Caching
{
    public class RedisCacheService : ICacheService
    {

        private readonly IDistributedCache _cache;
        private readonly IConfigurationSection _redisConfig;


        public RedisCacheService(IDistributedCache cache, IConfiguration configuration)
        {
            _cache = cache;
            _redisConfig = configuration.GetSection("Redis");
        }

        public T Get<T>(string key)
        {
            if (!_redisConfig.GetValue<bool>("UseCache"))
            {
                return default;
            }

            var value = _cache.GetString(key);

            if (value != null)
            {
                return JsonConvert.DeserializeObject<T>(value);
            }

            return default;
        }

        public T Set<T>(string key, T value)
        {
            if (!_redisConfig.GetValue<bool>("UseCache"))
            {
                return default;
            }
            var options = new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(_redisConfig.GetValue<int>("ExpireInHours")),
                SlidingExpiration = TimeSpan.FromMinutes(10)
            };

            _cache.SetString(key, JsonConvert.SerializeObject(value), options);

            return value;
        }

        public T Set<T>(string key, T value, TimeSpan expiration)
        {
            if (!_redisConfig.GetValue<bool>("UseCache"))
            {
                return default;
            }
            var options = new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = expiration,
                SlidingExpiration = TimeSpan.FromMinutes(10)
            };

            _cache.SetString(key, JsonConvert.SerializeObject(value), options);

            return value;
        }

        public void Remove(string key)
        {
            if (!_redisConfig.GetValue<bool>("UseCache"))
            {
                return;
            }
            _cache.Remove(key);
        }

        public void Clear()
        {
            if (!_redisConfig.GetValue<bool>("UseCache"))
            {
                return;
            }

            var configuration = $"{_redisConfig.GetValue<string>("Server")}:{_redisConfig.GetValue<int>("Port")}";
            var configurationOptions = Redis.ConfigurationOptions.Parse(configuration);
            configurationOptions.Password = _redisConfig.GetValue<string>("Password");
            configurationOptions.AllowAdmin = true;
            using var redis = Redis.ConnectionMultiplexer.Connect(configurationOptions);
            var server = redis.GetServer(configuration);
            server.FlushDatabase();
        }

        public void Clear(string pattern)
        {
            if (!_redisConfig.GetValue<bool>("UseCache"))
            {
                return;
            }
            var configuration = $"{_redisConfig.GetValue<string>("Server")}:{_redisConfig.GetValue<int>("Port")}";
            var configurationOptions = Redis.ConfigurationOptions.Parse(configuration);
            configurationOptions.Password = _redisConfig.GetValue<string>("Password");
            configurationOptions.AllowAdmin = true;
            using var redis = Redis.ConnectionMultiplexer.Connect(configurationOptions);
            var server = redis.GetServer(configuration);
            var db = redis.GetDatabase();
            foreach (var key in server.Keys(pattern: pattern))
            {
                db.KeyDelete(key);
            }
        }
    }

    public static class RedisCacheExtensions
    {
        public static IServiceCollection AddRedisCacheService(this IServiceCollection serviceCollection)
        {
            serviceCollection.AddScoped<ICacheService, RedisCacheService>();
            return serviceCollection;
        }
    }
}
