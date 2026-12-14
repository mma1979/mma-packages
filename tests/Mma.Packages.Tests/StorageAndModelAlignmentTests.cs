using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Mma.Common.Infrastructure;
using Mma.Core.Database.Tables;
using Mma.Core.Models;
using Mma.EntityFramework;
using Mma.Mapping.Mapster;
using Mma.Storage.Minio;
using NUnit.Framework;

namespace Mma.Packages.Tests;

public class StorageAndModelAlignmentTests
{
    [Test]
    public void DeleteModel_DeletedBy_Is_Nullable_Guid()
    {
        var prop = typeof(DeleteModel).GetProperty(nameof(DeleteModel.DeletedBy));
        Assert.That(prop, Is.Not.Null);
        Assert.That(prop!.PropertyType, Is.EqualTo(typeof(Guid?)));
    }

    [Test]
    public async Task AttachmentsService_Find_By_Guid_Returns_Mapped_AttachmentDto()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new ApplicationDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var attachmentId = Guid.CreateVersion7();
        var attachment = new Attachment { Id = attachmentId };
        var entry = db.Entry(attachment);
        entry.Property(a => a.AttachmentName).CurrentValue = "invoice.pdf";
        entry.Property(a => a.FilePath).CurrentValue = "2026/12/invoice.pdf";
        entry.Property(a => a.ContentType).CurrentValue = "application/pdf";
        entry.Property(a => a.Key).CurrentValue = "k1";
        db.Attachments.Add(attachment);
        await db.SaveChangesAsync();

        var services = new ServiceCollection();
        services.AddMmaMapster();
        using var provider = services.BuildServiceProvider();
        var mapper = provider.GetRequiredService<IObjectMapper>();

        var service = new AttachmentsService(db, new StubHostEnvironment(), mapper);

        var foundSync = service.Find(attachmentId);
        var foundAsync = await service.FindAsync(attachmentId);

        Assert.That(foundSync, Is.Not.Null);
        Assert.That(foundSync!.AttachmentName, Is.EqualTo("invoice.pdf"));
        Assert.That(foundAsync, Is.Not.Null);
        Assert.That(foundAsync!.AttachmentName, Is.EqualTo("invoice.pdf"));
    }

    private sealed class StubHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "Mma.Packages.Tests";
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
