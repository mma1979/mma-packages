using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Caching.Memory;
using Mma.Caching;
using Mma.Common.Extensions;
using NUnit.Framework;

namespace Mma.Packages.Tests;

public class DeterministicHashingAndCacheTests
{
    [Test]
    public void ExtractPin_Is_Deterministic_Across_Processes_And_Handles_Edge_Inputs()
    {
        const string input = "user@example.com";
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        ulong numeric = BitConverter.ToUInt64(hash, 0);
        string expected6 = (numeric % 1_000_000UL).ToString("D6", CultureInfo.InvariantCulture);

        Assert.That(input.ExtractPin(), Is.EqualTo(expected6));
        Assert.That(input.VirifyPin(expected6), Is.True);
        Assert.That(input.VerifyPin(expected6), Is.True);
        Assert.That(input.VerifyPin("000000" == expected6 ? "000001" : "000000"), Is.False);

        // Edge inputs: empty string and Unicode must never throw
        Assert.That("".ExtractPin().Length, Is.EqualTo(6));
        Assert.That("مستخدم@example.com".ExtractPin(8).Length, Is.EqualTo(8));
        Assert.Throws<ArgumentOutOfRangeException>(() => input.ExtractPin(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => input.ExtractPin(19));
    }

    [Test]
    public void ToDeterministicHash_Produces_Stable_16Char_LowerHex()
    {
        var h1 = "Notification:GetAll_Page1".ToDeterministicHash();
        var h2 = "Notification:GetAll_Page1".ToDeterministicHash();

        Assert.That(h1, Is.EqualTo(h2));
        Assert.That(h1.Length, Is.EqualTo(16));
        Assert.That(h1, Is.EqualTo(h1.ToLowerInvariant()));
    }

    [Test]
    public void MemoryCacheService_Clear_Pattern_Removes_Only_Matching_Keys()
    {
        using var memoryCache = new MemoryCache(new MemoryCacheOptions());
        var service = new MemoryCacheService(memoryCache);

        service.Set("Notification:a1", "first");
        service.Set("Notification:a2", "second", TimeSpan.FromMinutes(5));
        service.Set("UserProfile:u1", "keep-me");

        service.Clear("Notification:");

        Assert.That(service.Get<string>("Notification:a1"), Is.Null);
        Assert.That(service.Get<string>("Notification:a2"), Is.Null);
        Assert.That(service.Get<string>("UserProfile:u1"), Is.EqualTo("keep-me"));
    }
}
