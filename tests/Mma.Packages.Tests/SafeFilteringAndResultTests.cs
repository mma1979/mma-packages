using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Mma.AspNetCore.Infrastructure.Extensions;
using Mma.Common.Infrastructure;
using Mma.Common.Models;
using Mma.Core.Models;
using Mma.EntityFramework.Extensions;
using NUnit.Framework;

namespace Mma.Packages.Tests;

public class SafeFilteringAndResultTests
{
    private sealed record SampleItem(Guid Id, string Name, int Priority);

    [Test]
    public void ApplySafeFilters_And_OrderBy_Filter_AllowListed_Fields_And_Reject_Disallowed_Fields()
    {
        var items = new[]
        {
            new SampleItem(Guid.CreateVersion7(), "Alpha", 2),
            new SampleItem(Guid.CreateVersion7(), "Beta", 1),
            new SampleItem(Guid.CreateVersion7(), "Alpine", 3),
        }.AsQueryable();

        var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Name", "Priority" };

        var filtered = items.ApplySafeFilters(
            [new FilterClause("Name", "startswith", "Al"), new FilterClause("Priority", "gte", "2")],
            allowed);
        Assert.That(filtered.IsSuccess, Is.True);

        var sorted = filtered.Value.ApplySafeOrderBy("Priority", descending: true, allowed);
        Assert.That(sorted.IsSuccess, Is.True);

        var list = sorted.Value.ToList();
        Assert.That(list.Select(x => x.Name), Is.EqualTo(new[] { "Alpine", "Alpha" }));

        // Disallowed field or injection payload must fail safely
        var blocked = items.ApplySafeFilters(
            [new FilterClause("Id.GetType()", "eq", "evil")],
            allowed);
        Assert.That(blocked.IsFailure, Is.True);
        Assert.That(blocked.Error.Code, Is.EqualTo("Filter.FieldNotAllowed"));
    }

    [Test]
    public void AddMmaApiControllers_Configures_SystemTextJson_CamelCase_And_IgnoreCycles()
    {
        var services = new ServiceCollection();
        services.AddMmaApiControllers();
        using var provider = services.BuildServiceProvider();

        var jsonOptions = provider.GetRequiredService<IOptions<JsonOptions>>().Value;
        Assert.That(jsonOptions.JsonSerializerOptions.PropertyNamingPolicy, Is.EqualTo(JsonNamingPolicy.CamelCase));
        Assert.That(jsonOptions.JsonSerializerOptions.ReferenceHandler, Is.EqualTo(ReferenceHandler.IgnoreCycles));
        Assert.That(jsonOptions.JsonSerializerOptions.DefaultIgnoreCondition, Is.EqualTo(JsonIgnoreCondition.WhenWritingNull));
    }

    [Test]
    public void PagedResult_Preserves_Pagination_Metadata()
    {
        var page = new PagedResult<string>(["a", "b"], Total: 10, PageNumber: 1, PageSize: 2);
        Assert.That(page.Items.Count, Is.EqualTo(2));
        Assert.That(page.Total, Is.EqualTo(10));
        Assert.That(page.PageNumber, Is.EqualTo(1));
        Assert.That(page.PageSize, Is.EqualTo(2));
    }
}
