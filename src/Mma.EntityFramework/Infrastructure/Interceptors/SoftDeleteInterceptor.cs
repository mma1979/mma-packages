namespace Mma.EntityFramework.Infrastructure.Interceptors;

public class SoftDeleteInterceptor : SaveChangesInterceptor, IInterceptor
{
    private readonly CurrentUserService _currentUserService;

    public SoftDeleteInterceptor(CurrentUserService currentUserService)
    {
        _currentUserService = currentUserService;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        ApplySoftDelete(eventData.Context);
        return new ValueTask<InterceptionResult<int>>(result);
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        ApplySoftDelete(eventData.Context);
        return result;
    }

    private void ApplySoftDelete(DbContext? context)
    {
        if (context is null)
            return;

        var now = DateTime.UtcNow;
        var currentUser = _currentUserService.GetCurrentUser();

        foreach (var entry in context.ChangeTracker.Entries().Where(x => x.State == EntityState.Deleted))
        {
            if (entry.Entity is IAuditEntity delete)
            {
                entry.State = EntityState.Modified;
                delete.IsDeleted = true;
                delete.DeletedDate = now;
                delete.DeletedBy = currentUser;
                delete.ModifiedDate = now;
                delete.ModifiedBy = currentUser;
            }
        }
    }
}
