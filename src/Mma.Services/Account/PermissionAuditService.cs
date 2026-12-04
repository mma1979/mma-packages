using System.Threading;
using System.Threading.Channels;
using Microsoft.Extensions.Hosting;
using Mma.Core.Models.Account;

namespace Mma.Services.Account;

public class PermissionAuditService
{
    private readonly Channel<PermissionAuditLog> _channel;

    public PermissionAuditService()
    {
        _channel = Channel.CreateBounded<PermissionAuditLog>(new BoundedChannelOptions(10_000)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = false
        });
    }

    internal ChannelReader<PermissionAuditLog> Reader => _channel.Reader;

    public void EnqueueAudit(
        Guid userId,
        string resource,
        string action,
        bool isGranted,
        string decisionReason = null,
        string ipAddress = null,
        string userAgent = null)
    {
        var log = new PermissionAuditLog
        {
            UserId = userId,
            Resource = resource ?? string.Empty,
            Action = action ?? string.Empty,
            IsGranted = isGranted,
            DecisionReason = decisionReason,
            IpAddress = ipAddress,
            UserAgent = userAgent?.Length > 500 ? userAgent[..500] : userAgent,
            CreatedAt = DateTime.UtcNow
        };

        _channel.Writer.TryWrite(log);
    }

    public Task LogAuditAsync(
        Guid userId,
        string resource,
        string action,
        bool isGranted,
        string ipAddress = null,
        string userAgent = null,
        string decisionReason = null)
    {
        EnqueueAudit(userId, resource, action, isGranted, decisionReason, ipAddress, userAgent);
        return Task.CompletedTask;
    }
}

public sealed class PermissionAuditBackgroundService : BackgroundService
{
    private const int MaxBatchSize = 100;
    private readonly PermissionAuditService _auditService;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<PermissionAuditBackgroundService> _logger;

    public PermissionAuditBackgroundService(
        PermissionAuditService auditService,
        IServiceScopeFactory scopeFactory,
        ILogger<PermissionAuditBackgroundService> logger)
    {
        _auditService = auditService;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var batch = new List<PermissionAuditLog>(MaxBatchSize);
        var reader = _auditService.Reader;

        while (await reader.WaitToReadAsync(stoppingToken).ConfigureAwait(false))
        {
            batch.Clear();
            while (batch.Count < MaxBatchSize && reader.TryRead(out var item))
            {
                batch.Add(item);
            }

            if (batch.Count == 0)
            {
                continue;
            }

            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AuthenticationDbContext>();
                await db.PermissionAuditLogs.AddRangeAsync(batch, stoppingToken).ConfigureAwait(false);
                await db.SaveChangesAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to persist {Count} permission audit log entries.", batch.Count);
            }
        }
    }
}
