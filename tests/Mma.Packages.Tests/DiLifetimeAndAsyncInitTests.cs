using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Mma.Caching;
using Mma.EntityFramework;
using Mma.RestClient;
using Mma.Services.Account;
using NUnit.Framework;

namespace Mma.Packages.Tests;

public class DiLifetimeAndAsyncInitTests
{
    [Test]
    public void AddRestHelper_Scoped_Isolates_Instances_And_BaseUrl_Across_Scopes()
    {
        var services = new ServiceCollection();
        services.AddRestHelper(r => r.BaseUrl = "https://default.example.test", ServiceLifetime.Scoped);

        using var provider = services.BuildServiceProvider();

        RestHelper scope1Helper;
        using (var scope1 = provider.CreateScope())
        {
            scope1Helper = scope1.ServiceProvider.GetRequiredService<RestHelper>();
            Assert.That(scope1Helper.BaseUrl, Is.EqualTo("https://default.example.test"));
            scope1Helper.BaseUrl = "https://waha.mutated.test";
        }

        using (var scope2 = provider.CreateScope())
        {
            var scope2Helper = scope2.ServiceProvider.GetRequiredService<RestHelper>();
            Assert.That(scope2Helper, Is.Not.SameAs(scope1Helper));
            Assert.That(scope2Helper.BaseUrl, Is.EqualTo("https://default.example.test"));
        }
    }

    [Test]
    public async Task UserProfileService_Constructor_Does_Not_Block_On_Minio()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<AuthenticationDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var authDb = new AuthenticationDbContext(options);
        using var memoryCache = new MemoryCache(new MemoryCacheOptions());
        var cacheService = new MemoryCacheService(memoryCache);
        var config = new ConfigurationBuilder().Build();

        // Passing null MinioService proves constructor never calls _minioService.EnsureBucketExists().Wait()
        Assert.DoesNotThrow(() =>
        {
            using var service = new UserProfileService(
                authDb,
                NullLogger<UserProfileService>.Instance,
                cacheService,
                null!,
                config);
        });
    }
}
