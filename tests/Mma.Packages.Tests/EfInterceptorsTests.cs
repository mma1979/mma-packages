using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Mma.Core.Database.Tables;
using Mma.EntityFramework;
using Mma.EntityFramework.Infrastructure;
using Mma.EntityFramework.Infrastructure.Interceptors;
using NUnit.Framework;

namespace Mma.Packages.Tests;

public class EfInterceptorsTests
{
    [Test]
    public async Task Interceptors_Populate_Audit_Fields_And_Convert_Delete_To_SoftDelete()
    {
        var actorId = Guid.CreateVersion7();
        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("Id", actorId.ToString())], "Test"))
        };
        var currentUser = new CurrentUserService(new HttpContextAccessor { HttpContext = httpContext });

        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection)
            .AddInterceptors(
                new AuditCreateInterceptor(currentUser),
                new AuditUpdateInterceptor(currentUser),
                new SoftDeleteInterceptor(currentUser))
            .Options;

        await using var db = new ApplicationDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var id = Guid.CreateVersion7();
        var entity = new Attachment { Id = id };
        var entry = db.Entry(entity);
        entry.Property(a => a.AttachmentName).CurrentValue = "report.pdf";
        entry.Property(a => a.FilePath).CurrentValue = "2026/12/report.pdf";
        entry.Property(a => a.ContentType).CurrentValue = "application/pdf";
        entry.Property(a => a.Key).CurrentValue = "k1";

        db.Attachments.Add(entity);
        await db.SaveChangesAsync();

        Assert.That(entity.CreatedBy, Is.EqualTo(actorId));
        Assert.That(entity.CreatedDate, Is.Not.Null);
        Assert.That(entity.IsDeleted, Is.Not.True);

        // Soft delete
        db.Attachments.Remove(entity);
        await db.SaveChangesAsync();

        Assert.That(entity.IsDeleted, Is.True);
        Assert.That(entity.DeletedBy, Is.EqualTo(actorId));
        Assert.That(entity.DeletedDate, Is.Not.Null);

        // Default query filter hides soft-deleted row; IgnoreQueryFilters finds it
        Assert.That(await db.Attachments.FirstOrDefaultAsync(a => a.Id == id), Is.Null);
        Assert.That(await db.Attachments.IgnoreQueryFilters().FirstOrDefaultAsync(a => a.Id == id), Is.Not.Null);
    }
}
