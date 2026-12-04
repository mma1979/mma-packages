namespace Mma.EntityFramework.Infrastructure;


public class CurrentUserService
{
    private readonly IHttpContextAccessor _contextAccessor;
    public CurrentUserService(IHttpContextAccessor httpContextAccessor)
    {
        _contextAccessor = httpContextAccessor;
    }
    public Guid? GetCurrentUser()
    {
        var user = _contextAccessor.HttpContext?.User;
        if (user == null)
        {
            return null;
        }

        return Guid.TryParse(user.FindFirstValue("Id"), out var userId) && userId != Guid.Empty
            ? userId
            : null;
    }
}