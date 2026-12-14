using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;

namespace Mma.AspNetCore.Hubs
{
    [Authorize]
    public class DatabaseNotificationsHub : Hub
    {
        private readonly ApplicationDbContext _context;
        private readonly IHttpContextAccessor _contextAccessor;

        public DatabaseNotificationsHub(ApplicationDbContext context, IHttpContextAccessor contextAccessor)
        {
            _context = context;
            _contextAccessor = contextAccessor;
        }

        public async Task ReadMessages()
        {
            var user = Context?.User ?? _contextAccessor.HttpContext?.User;
            var rawUserId = user?.FindFirst("Id")?.Value ?? user?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!Guid.TryParse(rawUserId, out var userId))
            {
                return;
            }

            var cancellationToken = Context?.ConnectionAborted ?? CancellationToken.None;
            var messages = await _context.PushNotifications
                .AsNoTracking()
                .Where(e => e.NotificationStatus == NotificationStatuses.Pending
                            && e.IsRead == false
                            && e.UserId == userId)
                .ToListAsync(cancellationToken);

            if (messages.Count > 0)
            {
                await Clients.Caller.SendAsync("LoadData", messages, cancellationToken);
            }
        }
    }
}
