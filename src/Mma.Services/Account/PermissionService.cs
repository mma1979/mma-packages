using Mma.Core.Database.Views;
using Mma.Common.Helpers;

namespace Mma.Services.Account;

public sealed record PermissionEvaluationResult(
    bool IsAllowed,
    string DecisionReason,
    List<string> MatchedAllows,
    List<string> MatchedDenies);

public sealed record EffectivePermissionItem(
    string Resource,
    string Action,
    AclEffect Effect,
    string ResourceInstanceId);

public sealed record EffectivePermissionsSnapshot(
    Guid UserId,
    bool IsSuperAdmin,
    List<EffectivePermissionItem> Permissions);

public class PermissionService
{
    private const string GlobalEpochKey = "acl:epoch:global";
    private readonly AuthenticationDbContext _context;
    private readonly ICacheService _cacheService;

    public PermissionService(AuthenticationDbContext context, ICacheService cacheService)
    {
        _context = context;
        _cacheService = cacheService;
    }

    public void InvalidateAllAclCache()
    {
        _cacheService.Set(GlobalEpochKey, Guid.NewGuid().ToString("N"), TimeSpan.FromDays(30));
    }

    public void InvalidateUserAclCache(Guid userId)
    {
        _cacheService.Set(GetUserEpochKey(userId), Guid.NewGuid().ToString("N"), TimeSpan.FromDays(30));
    }

    public async Task<bool> UserHasPermissionForResourceAsync(
        Guid? userId,
        string resourceName,
        params string[] requiredPermissions)
    {
        var result = await EvaluateAsync(userId, resourceName, requiredPermissions, PermissionMatchMode.All).ConfigureAwait(false);
        return result.IsAllowed;
    }

    public async Task<PermissionEvaluationResult> EvaluateAsync(
        Guid? userId,
        string resourceName,
        string[] requiredPermissions,
        PermissionMatchMode matchMode = PermissionMatchMode.All,
        string resourceInstanceId = null)
    {
        if (userId == null || userId == Guid.Empty || string.IsNullOrWhiteSpace(resourceName)
            || requiredPermissions == null || requiredPermissions.Length == 0)
        {
            return new PermissionEvaluationResult(false, "InvalidRequest", [], []);
        }

        var snapshot = await GetOrLoadSnapshotAsync(userId.Value).ConfigureAwait(false);
        var now = DateTime.UtcNow;

        var matchedAllows = new List<string>();
        var matchedDenies = new List<string>();

        // Normalize required permissions (split any comma-delimited entries safely)
        var normalizedRequired = requiredPermissions
            .SelectMany(p => (p ?? string.Empty).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (normalizedRequired.Length == 0)
        {
            return new PermissionEvaluationResult(false, "NoRequiredPermissions", [], []);
        }

        // Filter candidate entries: active, not expired, matching resource + optional instance, and feature gate enabled
        var candidates = new List<CompiledAclEntry>();
        foreach (var entry in snapshot.Entries)
        {
            if (!entry.IsActive) continue;
            if (entry.ExpiresAtUtc.HasValue && entry.ExpiresAtUtc.Value <= now) continue;
            if (!string.IsNullOrEmpty(entry.ResourceInstanceId)
                && !string.Equals(entry.ResourceInstanceId, resourceInstanceId, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!WildcardHelper.IsResourceMatch(entry.ResourcePattern, resourceName))
            {
                continue;
            }

            // Feature-flag gate: disabled feature suppresses Allow, but NEVER suppresses Explicit Deny
            if (entry.FeatureId.HasValue && !entry.IsFeatureEnabledForPrincipal && entry.Effect == AclEffect.Allow)
            {
                continue;
            }

            candidates.Add(entry);
        }

        // Evaluate each required action with Explicit Deny > Explicit Allow > Implicit Deny
        var grantedCount = 0;
        var hasExplicitDeny = false;

        foreach (var reqAction in normalizedRequired)
        {
            var actionDenied = false;
            var actionAllowed = false;

            foreach (var entry in candidates)
            {
                if (entry.Actions.Any(ap => WildcardHelper.IsMatch(ap, reqAction)))
                {
                    var descriptor = $"{entry.ResourcePattern}:{entry.RawPermissionPattern}";
                    if (entry.Effect == AclEffect.Deny)
                    {
                        actionDenied = true;
                        matchedDenies.Add(descriptor);
                    }
                    else
                    {
                        actionAllowed = true;
                        matchedAllows.Add(descriptor);
                    }
                }
            }

            if (actionDenied)
            {
                hasExplicitDeny = true;
            }
            else if (actionAllowed || snapshot.IsSuperAdmin)
            {
                grantedCount++;
            }
        }

        if (hasExplicitDeny && matchMode == PermissionMatchMode.All)
        {
            return new PermissionEvaluationResult(false, "ExplicitDeny", matchedAllows, matchedDenies);
        }

        if (matchMode == PermissionMatchMode.All)
        {
            var allGranted = grantedCount == normalizedRequired.Length;
            var reason = allGranted
                ? (snapshot.IsSuperAdmin && matchedAllows.Count == 0 ? "SuperAdmin" : "ExplicitAllow")
                : "ImplicitDeny";
            return new PermissionEvaluationResult(allGranted, reason, matchedAllows, matchedDenies);
        }

        // MatchMode.Any: at least one required action granted without explicit deny
        var anyGranted = grantedCount > 0;
        var anyReason = anyGranted
            ? (snapshot.IsSuperAdmin && matchedAllows.Count == 0 ? "SuperAdmin" : "ExplicitAllow")
            : (hasExplicitDeny ? "ExplicitDeny" : "ImplicitDeny");
        return new PermissionEvaluationResult(anyGranted, anyReason, matchedAllows, matchedDenies);
    }

    public async Task<EffectivePermissionsSnapshot> GetEffectivePermissionsAsync(Guid userId)
    {
        var snapshot = await GetOrLoadSnapshotAsync(userId).ConfigureAwait(false);
        var now = DateTime.UtcNow;

        var items = new List<EffectivePermissionItem>();
        foreach (var entry in snapshot.Entries)
        {
            if (!entry.IsActive) continue;
            if (entry.ExpiresAtUtc.HasValue && entry.ExpiresAtUtc.Value <= now) continue;
            if (entry.FeatureId.HasValue && !entry.IsFeatureEnabledForPrincipal && entry.Effect == AclEffect.Allow) continue;

            foreach (var action in entry.Actions)
            {
                items.Add(new EffectivePermissionItem(entry.ResourcePattern, action, entry.Effect, entry.ResourceInstanceId));
            }
        }

        return new EffectivePermissionsSnapshot(userId, snapshot.IsSuperAdmin, items);
    }

    public async Task<List<VwAcl>> GetUserAclAsync(Guid userId)
    {
        var snapshot = await GetOrLoadSnapshotAsync(userId).ConfigureAwait(false);
        return snapshot.Entries.Select(e => new VwAcl
        {
            Id = e.Id,
            UserId = userId,
            ResourcePattern = e.ResourcePattern,
            PermissionPattern = e.RawPermissionPattern,
            Effect = e.Effect,
            IsActive = e.IsActive,
            ExpiresAtUtc = e.ExpiresAtUtc,
            ResourceInstanceId = e.ResourceInstanceId,
            ResourceId = e.ResourceId,
            FeatureIsEnabled = e.FeatureId.HasValue ? e.IsFeatureEnabledForPrincipal : null
        }).ToList();
    }

    private async Task<UserAclSnapshot> GetOrLoadSnapshotAsync(Guid userId)
    {
        var globalEpoch = _cacheService.Get<string>(GlobalEpochKey) ?? "0";
        var userEpoch = _cacheService.Get<string>(GetUserEpochKey(userId)) ?? "0";
        var cacheKey = $"acl:snap:{globalEpoch}:{userEpoch}:{userId}";

        var cached = _cacheService.Get<UserAclSnapshot>(cacheKey);
        if (cached != null)
        {
            return cached;
        }

        // Load user roles (respecting soft-delete filters on Roles and UserRoles)
        var userRoles = await _context.AppUserRoles
            .AsNoTracking()
            .Where(ur => ur.UserId == userId && ur.IsDeleted != true && ur.AppRole != null && ur.AppRole.IsDeleted != true)
            .Select(ur => new { ur.RoleId, ur.AppRole.Name })
            .ToListAsync()
            .ConfigureAwait(false);

        var roleIds = userRoles.Select(r => r.RoleId).ToHashSet();
        var isSuperAdmin = userRoles.Any(r => string.Equals(r.Name, Roles.ADMIN, StringComparison.OrdinalIgnoreCase));

        // Load active, non-deleted ACEs directly assigned to user OR any of user's active roles (no VW_ACLs view dependency!)
        var rawEntries = await _context.AccessControlEntries
            .AsNoTracking()
            .Include(a => a.Feature)
                .ThenInclude(f => f.FeatureFlags)
            .Where(a => a.IsDeleted != true && a.IsActive &&
                (a.AppUsers.Any(u => u.Id == userId && u.IsDeleted != true) ||
                 a.AppRoles.Any(r => roleIds.Contains(r.Id) && r.IsDeleted != true)))
            .ToListAsync()
            .ConfigureAwait(false);

        var compiled = new List<CompiledAclEntry>(rawEntries.Count);
        foreach (var ace in rawEntries)
        {
            if (string.IsNullOrWhiteSpace(ace.ResourcePattern) || string.IsNullOrWhiteSpace(ace.PermissionPattern))
            {
                continue;
            }

            var actions = ace.PermissionPattern
                .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

            if (actions.Length == 0)
            {
                continue;
            }

            var featureEnabled = ResolveFeatureEnabled(ace.Feature, userId, roleIds, ace.ResourceId);

            compiled.Add(new CompiledAclEntry
            {
                Id = ace.Id,
                ResourceId = ace.ResourceId,
                ResourcePattern = ace.ResourcePattern.Trim(),
                RawPermissionPattern = ace.PermissionPattern.Trim(),
                Actions = actions,
                Effect = ace.Effect,
                IsActive = ace.IsActive,
                ExpiresAtUtc = ace.ExpiresAtUtc,
                ResourceInstanceId = ace.ResourceInstanceId,
                FeatureId = ace.FeatureId,
                IsFeatureEnabledForPrincipal = featureEnabled
            });
        }

        var snapshot = new UserAclSnapshot
        {
            IsSuperAdmin = isSuperAdmin,
            Entries = compiled
        };

        _cacheService.Set(cacheKey, snapshot, TimeSpan.FromMinutes(10));
        return snapshot;
    }

    /// <summary>
    /// Deterministic feature-flag precedence: User > Role > Resource > Global.
    /// </summary>
    private static bool ResolveFeatureEnabled(AppFeature feature, Guid userId, HashSet<Guid> roleIds, Guid? resourceId)
    {
        if (feature == null)
        {
            return true;
        }

        if (feature.IsDeleted == true)
        {
            return false;
        }

        var activeFlags = feature.FeatureFlags?.Where(ff => ff.IsDeleted != true).ToList();
        if (activeFlags == null || activeFlags.Count == 0 || feature.Scope == FeatureScope.Global)
        {
            return feature.IsEnabled;
        }

        // 1. User-level override
        var userFlag = activeFlags.FirstOrDefault(ff => ff.ScopeIdentifier == userId);
        if (userFlag != null)
        {
            return userFlag.IsEnabled;
        }

        // 2. Role-level override (any enabled role flag wins for rollout; if all matching role flags are false -> false)
        var roleFlags = activeFlags.Where(ff => ff.ScopeIdentifier.HasValue && roleIds.Contains(ff.ScopeIdentifier.Value)).ToList();
        if (roleFlags.Count > 0)
        {
            return roleFlags.Any(ff => ff.IsEnabled);
        }

        // 3. Resource-level override
        if (resourceId.HasValue)
        {
            var resourceFlag = activeFlags.FirstOrDefault(ff => ff.ScopeIdentifier == resourceId.Value);
            if (resourceFlag != null)
            {
                return resourceFlag.IsEnabled;
            }
        }

        // 4. Global fallback
        return feature.IsEnabled;
    }

    private static string GetUserEpochKey(Guid userId) => $"acl:epoch:user:{userId}";

    private sealed class UserAclSnapshot
    {
        public bool IsSuperAdmin { get; set; }
        public List<CompiledAclEntry> Entries { get; set; } = [];
    }

    private sealed class CompiledAclEntry
    {
        public Guid Id { get; set; }
        public Guid? ResourceId { get; set; }
        public string ResourcePattern { get; set; }
        public string RawPermissionPattern { get; set; }
        public string[] Actions { get; set; } = [];
        public AclEffect Effect { get; set; } = AclEffect.Allow;
        public bool IsActive { get; set; } = true;
        public DateTime? ExpiresAtUtc { get; set; }
        public string ResourceInstanceId { get; set; }
        public Guid? FeatureId { get; set; }
        public bool IsFeatureEnabledForPrincipal { get; set; } = true;
    }
}
