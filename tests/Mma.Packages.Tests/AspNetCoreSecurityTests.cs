using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using Mma.AspNetCore.Hubs;
using Mma.AspNetCore.Infrastructure;
using Mma.AspNetCore.Infrastructure.Middlewares;
using Mma.Common;
using Mma.Common.Infrastructure;
using Mma.Core.Database.Notifications;
using Mma.Core.Enums;
using Mma.EntityFramework;
using NUnit.Framework;

namespace Mma.Packages.Tests;

public class AspNetCoreSecurityTests
{
    [Test]
    public async Task RequestSanitizationMiddleware_Preserves_Json_Apostrophes_And_Neutralizes_Script_Tags()
    {
        var middleware = new RequestSanitizationMiddleware();
        var originalJson = """{"name":"O'Brien","note":"don't break","bio":"<SCRIPT>alert(1)</SCRIPT>"}""";

        var context = new DefaultHttpContext();
        context.Request.ContentType = "application/json; charset=utf-8";
        var bytes = Encoding.UTF8.GetBytes(originalJson);
        context.Request.Body = new MemoryStream(bytes);
        context.Request.ContentLength = bytes.Length;

        string? downstreamBody = null;
        await middleware.InvokeAsync(context, async ctx =>
        {
            using var reader = new StreamReader(ctx.Request.Body, Encoding.UTF8);
            downstreamBody = await reader.ReadToEndAsync();
        });

        Assert.That(downstreamBody, Is.Not.Null);
        using var doc = JsonDocument.Parse(downstreamBody!);
        Assert.That(doc.RootElement.GetProperty("name").GetString(), Is.EqualTo("O'Brien"));
        Assert.That(doc.RootElement.GetProperty("note").GetString(), Is.EqualTo("don't break"));
        Assert.That(doc.RootElement.GetProperty("bio").GetString(), Is.EqualTo("&lt;script&gt;alert(1)&lt;/script&gt;"));
    }

    [Test]
    public async Task DatabaseNotificationsHub_ReadMessages_Sends_Only_To_Caller_And_Does_Not_Spin()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new ApplicationDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var callerId = Guid.CreateVersion7();
        var otherUserId = Guid.CreateVersion7();

        var callerMsg = new PushNotification();
        var callerEntry = db.Entry(callerMsg);
        callerEntry.Property(e => e.Id).CurrentValue = Guid.CreateVersion7();
        callerEntry.Property(e => e.UserId).CurrentValue = callerId;
        callerEntry.Property(e => e.NotificationStatus).CurrentValue = NotificationStatuses.Pending;
        callerEntry.Property(e => e.IsRead).CurrentValue = false;

        var otherMsg = new PushNotification();
        var otherEntry = db.Entry(otherMsg);
        otherEntry.Property(e => e.Id).CurrentValue = Guid.CreateVersion7();
        otherEntry.Property(e => e.UserId).CurrentValue = otherUserId;
        otherEntry.Property(e => e.NotificationStatus).CurrentValue = NotificationStatuses.Pending;
        otherEntry.Property(e => e.IsRead).CurrentValue = false;

        db.PushNotifications.AddRange(callerMsg, otherMsg);
        await db.SaveChangesAsync();

        var callerProxy = new RecordingClientProxy();
        var allProxy = new RecordingClientProxy();
        var clients = new StubHubCallerClients(callerProxy, allProxy);
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim("Id", callerId.ToString())], "Test"));

        var hub = new DatabaseNotificationsHub(db, new HttpContextAccessor())
        {
            Clients = clients,
            Context = new StubHubCallerContext(principal)
        };

        await hub.ReadMessages();

        Assert.That(allProxy.Invocations, Is.Empty, "Hub must never broadcast user notifications to Clients.All.");
        Assert.That(callerProxy.Invocations.Count, Is.EqualTo(1));
        Assert.That(callerProxy.Invocations[0].Method, Is.EqualTo("LoadData"));
        var payload = callerProxy.Invocations[0].Args[0] as List<PushNotification>;
        Assert.That(payload, Is.Not.Null);
        Assert.That(payload!.Count, Is.EqualTo(1));
        Assert.That(payload[0].UserId, Is.EqualTo(callerId));
    }

    [Test]
    public async Task JwtAuthenticationMiddleware_Allows_Native_OpenApi_Endpoint_Without_Token()
    {
        var nextCalled = false;
        var middleware = new JwtAuthenticationMiddleware(
            _ =>
            {
                nextCalled = true;
                return Task.CompletedTask;
            },
            new TokenValidationParameters(),
            new ConfigurationBuilder().Build());

        var context = new DefaultHttpContext();
        context.Request.Path = "/openapi/v1.json";

        await middleware.Invoke(context);

        Assert.That(nextCalled, Is.True);
        Assert.That(context.Response.StatusCode, Is.EqualTo(StatusCodes.Status200OK));
    }

    [Test]
    public void CustomResults_Problem_Returns_400_For_ErrorType_Problem()
    {
        var failure = Result.Failure(Error.Problem("Orders.InvalidState", "Order cannot be cancelled."));
        var result = CustomResults.Problem(failure);

        Assert.That(result, Is.InstanceOf<ProblemHttpResult>());
        var problemResult = (ProblemHttpResult)result;
        Assert.That(problemResult.StatusCode, Is.EqualTo(StatusCodes.Status400BadRequest));
        Assert.That(problemResult.ProblemDetails.Title, Is.EqualTo("Orders.InvalidState"));
    }

    private sealed class RecordingClientProxy : ISingleClientProxy
    {
        public List<(string Method, object?[] Args)> Invocations { get; } = [];

        public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default)
        {
            Invocations.Add((method, args));
            return Task.CompletedTask;
        }

        public Task<T> InvokeCoreAsync<T>(string method, object?[] args, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class StubHubCallerClients(ISingleClientProxy caller, IClientProxy all) : IHubCallerClients
    {
        public ISingleClientProxy Caller => caller;
        IClientProxy IHubCallerClients<IClientProxy>.Caller => caller;
        public IClientProxy All => all;
        public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => all;
        public ISingleClientProxy Client(string connectionId) => caller;
        IClientProxy IHubClients<IClientProxy>.Client(string connectionId) => caller;
        public IClientProxy Clients(IReadOnlyList<string> connectionIds) => all;
        public IClientProxy Group(string groupName) => all;
        public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) => all;
        public IClientProxy Groups(IReadOnlyList<string> groupNames) => all;
        public IClientProxy Others => all;
        public IClientProxy OthersInGroup(string groupName) => all;
        public IClientProxy User(string userId) => all;
        public IClientProxy Users(IReadOnlyList<string> userIds) => all;
    }

    private sealed class StubHubCallerContext(ClaimsPrincipal user) : HubCallerContext
    {
        public override string ConnectionId => "conn-1";
        public override string? UserIdentifier => user.FindFirst("Id")?.Value;
        public override ClaimsPrincipal? User => user;
        public override IDictionary<object, object?> Items { get; } = new Dictionary<object, object?>();
        public override IFeatureCollection Features => new FeatureCollection();
        public override CancellationToken ConnectionAborted => CancellationToken.None;
        public override void Abort() { }
    }
}
