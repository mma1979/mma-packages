using Microsoft.EntityFrameworkCore;
using Mma.EntityFramework;
using NUnit.Framework;

namespace Mma.Packages.Tests;

[TestFixture]
public class DbContextModelTests
{
    private sealed class CustomApplicationDbContext(DbContextOptions<CustomApplicationDbContext> options)
        : ApplicationDbContext(options);

    private sealed class CustomAuthenticationDbContext(DbContextOptions<CustomAuthenticationDbContext> options)
        : AuthenticationDbContext(options);

    [Test]
    public void SubclassedApplicationDbContext_BuildsModelCleanly()
    {
        var options = new DbContextOptionsBuilder<CustomApplicationDbContext>()
            .UseSqlite("Data Source=:memory:")
            .Options;

        using var db = new CustomApplicationDbContext(options);
        var entityTypes = db.Model.GetEntityTypes().Select(e => e.ClrType.Name).ToHashSet();

        Assert.That(entityTypes, Does.Contain("SysSetting"));
        Assert.That(entityTypes, Does.Contain("Attachment"));
        Assert.That(entityTypes, Does.Contain("Notification"));
        Assert.That(entityTypes, Does.Contain("Language"));
        Assert.That(entityTypes, Does.Not.Contain("AppUser"));
    }

    [Test]
    public void SubclassedAuthenticationDbContext_BuildsModelCleanly()
    {
        var options = new DbContextOptionsBuilder<CustomAuthenticationDbContext>()
            .UseSqlite("Data Source=:memory:")
            .Options;

        using var db = new CustomAuthenticationDbContext(options);
        var entityTypes = db.Model.GetEntityTypes().Select(e => e.ClrType.Name).ToHashSet();

        Assert.That(entityTypes, Does.Contain("AppUser"));
        Assert.That(entityTypes, Does.Contain("AppRole"));
        Assert.That(entityTypes, Does.Contain("AppAccessControlEntry"));
        Assert.That(entityTypes, Does.Contain("VwAcl"));
    }
}
