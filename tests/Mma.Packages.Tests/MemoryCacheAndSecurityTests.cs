using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Mma.Caching;
using Mma.Common.Infrastructure;
using NUnit.Framework;

namespace Mma.Packages.Tests;

public class MemoryCacheAndSecurityTests
{
    [Test]
    public async Task MemoryCacheService_Honors_Expiration()
    {
        using var memoryCache = new MemoryCache(new MemoryCacheOptions());
        var service = new MemoryCacheService(memoryCache);

        service.Set("ephemeral", "hello", TimeSpan.FromMilliseconds(80));
        Assert.That(service.Get<string>("ephemeral"), Is.EqualTo("hello"));

        await Task.Delay(160);
        Assert.That(service.Get<string>("ephemeral"), Is.Null);
    }

    [Test]
    public void AddMemoryCacheService_Resolves_Without_BuildServiceProvider_Error()
    {
        var services = new ServiceCollection();
        services.AddMemoryCacheService();

        using var provider = services.BuildServiceProvider();
        var cache = provider.GetRequiredService<ICacheService>();

        cache.Set("k1", "v1", TimeSpan.FromMinutes(1));
        Assert.That(cache.Get<string>("k1"), Is.EqualTo("v1"));
        cache.Remove("k1");
        Assert.That(cache.Get<string>("k1"), Is.Null);
    }

    [Test]
    public void PasswordHasher_Hashes_And_Verifies_Correctly()
    {
        var hasher = new PasswordHasher();
        var hash1 = hasher.Hash("P@ssw0rd!2026");
        var hash2 = hasher.Hash("P@ssw0rd!2026");

        Assert.That(hash1, Is.Not.EqualTo(hash2));
        Assert.That(hasher.Verify("P@ssw0rd!2026", hash1), Is.True);
        Assert.That(hasher.Verify("WrongPassword!", hash1), Is.False);
    }
}
