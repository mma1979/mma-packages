using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Mma.AspNetCore.Infrastructure;
using Mma.Blazor.Components;
using Mma.Caching;
using Mma.Common;
using Mma.Common.Infrastructure;
using Mma.Email;
using Mma.ML;
using Mma.Payments.Stripe.Models;
using Mma.Sms;
using NUnit.Framework;

namespace Mma.Packages.Tests;

[TestFixture]
public class Wave1CoverageAndContractsTests
{
    [TestCase(ErrorType.Unauthorized, StatusCodes.Status401Unauthorized)]
    [TestCase(ErrorType.Forbidden, StatusCodes.Status403Forbidden)]
    [TestCase(ErrorType.TooManyRequests, StatusCodes.Status429TooManyRequests)]
    [TestCase(ErrorType.Problem, StatusCodes.Status400BadRequest)]
    [TestCase(ErrorType.NotFound, StatusCodes.Status404NotFound)]
    [TestCase(ErrorType.Conflict, StatusCodes.Status409Conflict)]
    public void CustomResults_Problem_Maps_All_ErrorTypes_To_Rfc9457_StatusCodes(ErrorType type, int expectedStatus)
    {
        var error = new Error("Test.Code", "Test detail", type);
        var result = CustomResults.Problem(Result.Failure(error));

        Assert.That(result, Is.InstanceOf<ProblemHttpResult>());
        var problem = (ProblemHttpResult)result;
        Assert.That(problem.StatusCode, Is.EqualTo(expectedStatus));
        Assert.That(problem.ProblemDetails.Type, Does.StartWith("https://datatracker.ietf.org/doc/html/rfc"));
    }

    [Test]
    public async Task GlobalExceptionHandler_Writes_ApplicationProblemJson_With_Rfc9110_Type()
    {
        var handler = new GlobalExceptionHandler(NullLogger<GlobalExceptionHandler>.Instance);
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        var handled = await handler.TryHandleAsync(context, new InvalidOperationException("boom"), CancellationToken.None);

        Assert.That(handled, Is.True);
        Assert.That(context.Response.StatusCode, Is.EqualTo(StatusCodes.Status500InternalServerError));
        Assert.That(context.Response.ContentType, Does.StartWith("application/problem+json"));
    }

    [Test]
    public void AddMemoryCacheService_Defaults_To_Singleton_So_ClearPattern_Works_Across_Scopes()
    {
        var services = new ServiceCollection();
        services.AddMemoryCacheService();
        using var provider = services.BuildServiceProvider();

        using (var scope1 = provider.CreateScope())
        {
            var cache1 = scope1.ServiceProvider.GetRequiredService<ICacheService>();
            cache1.Set("orders:1", "alpha");
            cache1.Set("users:1", "beta");
        }

        using (var scope2 = provider.CreateScope())
        {
            var cache2 = scope2.ServiceProvider.GetRequiredService<ICacheService>();
            cache2.Clear("orders:");
            Assert.That(cache2.Get<string>("orders:1"), Is.Null);
            Assert.That(cache2.Get<string>("users:1"), Is.EqualTo("beta"));
        }
    }

    [Test]
    public void MLHelper_NgramTokens_Tokenizes_Input_Text()
    {
        var tokens = MLHelper.NgramTokens("modern architecture ai", 1);
        Assert.That(tokens, Is.Not.Null);
        Assert.That(tokens, Does.Contain("modern"));
    }

    [Test]
    public void Remaining_Five_Packages_Expose_Expected_Public_Contracts()
    {
        Assert.That(typeof(IEmailService).IsInterface, Is.True);
        Assert.That(typeof(ISmsService).IsInterface, Is.True);
        Assert.That(typeof(OPTFluentValidator<>).IsPublic, Is.True);
        var payment = new PaymentIntentCreateRequest { Amount = 1000, Currency = "usd" };
        Assert.That(payment.Amount, Is.EqualTo(1000));
        Assert.That(payment.Currency, Is.EqualTo("usd"));
    }
}
