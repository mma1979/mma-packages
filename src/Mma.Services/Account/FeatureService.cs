namespace Mma.Services.Account;

public class FeatureService
{
    private readonly AuthenticationDbContext _context;

    public FeatureService(AuthenticationDbContext context)
    {
        _context = context;
    }

    public async Task<bool> IsFeatureEnabledAsync(string featureName, string userId = null, string roleId = null, string resourceId = null)
    {
        if (string.IsNullOrWhiteSpace(featureName))
        {
            return false;
        }

        var feature = await _context.Features
            .AsNoTracking()
            .Include(f => f.FeatureFlags)
            .FirstOrDefaultAsync(f => f.Name == featureName && f.IsDeleted != true);

        if (feature == null)
        {
            return false;
        }

        if (feature.Scope == FeatureScope.Global)
        {
            return feature.IsEnabled;
        }

        string scopeIdentifier = feature.Scope switch
        {
            FeatureScope.User => userId,
            FeatureScope.Role => roleId,
            FeatureScope.Resource => resourceId,
            _ => null
        };

        if (!Guid.TryParse(scopeIdentifier, out var parsedScopeId))
        {
            return feature.IsEnabled;
        }

        var featureFlag = feature.FeatureFlags
            ?.FirstOrDefault(ff => ff.IsDeleted != true && ff.ScopeIdentifier == parsedScopeId);

        return featureFlag?.IsEnabled ?? feature.IsEnabled;
    }
}
