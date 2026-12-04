using Microsoft.Extensions.DependencyInjection;
using Mma.Common.Infrastructure;
using Mma.Core.Database.Identity;
using Mma.Core.Models.Identity.AppUser;
using Mma.Mapping.AutoMapper;
using Mma.Mapping.Mapster;
using NUnit.Framework;

namespace Mma.Packages.Tests;

[TestFixture]
public class ObjectMapperTests
{
    [Test]
    public void AddMmaAutoMapper_MapsAppUserToReadModel()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMmaAutoMapper();

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var mapper = scope.ServiceProvider.GetRequiredService<IObjectMapper>();

        var user = new AppUser(new AppUserModifyModel
        {
            Id = Guid.NewGuid(),
            UserName = "alice",
            Email = "alice@example.com",
            FullName = "Alice Smith"
        });

        var dto = mapper.Map<AppUserReadModel>(user);

        Assert.That(dto, Is.Not.Null);
        Assert.That(dto.UserName, Is.EqualTo("alice"));
        Assert.That(dto.Email, Is.EqualTo("alice@example.com"));
        Assert.That(dto.FullName, Is.EqualTo("Alice Smith"));
    }

    [Test]
    public void AddMmaMapster_MapsAppUserToReadModel()
    {
        var services = new ServiceCollection();
        services.AddMmaMapster();

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var mapper = scope.ServiceProvider.GetRequiredService<IObjectMapper>();

        var user = new AppUser(new AppUserModifyModel
        {
            Id = Guid.NewGuid(),
            UserName = "bob",
            Email = "bob@example.com",
            FullName = "Bob Jones"
        });

        var dto = mapper.Map<AppUserReadModel>(user);

        Assert.That(dto, Is.Not.Null);
        Assert.That(dto.UserName, Is.EqualTo("bob"));
        Assert.That(dto.Email, Is.EqualTo("bob@example.com"));
        Assert.That(dto.FullName, Is.EqualTo("Bob Jones"));
    }
}
