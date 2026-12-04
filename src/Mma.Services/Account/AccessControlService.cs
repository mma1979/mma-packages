using Mma.Core.Models.Identity.AppResource;

using System.Data;

namespace Mma.Services.Account;

public class AccessControlService
{
    private readonly ILogger<AccessControlService> _logger;
    private readonly AuthenticationDbContext _authenticationDbContext;
    private readonly ApplicationDbContext _applicationDbContext;
    private readonly IObjectMapper _mapper;
    private readonly PermissionService _permissionService;

    public AccessControlService(
        ILogger<AccessControlService> logger,
        AuthenticationDbContext authenticationDbContext,
        ApplicationDbContext applicationDbContext,
        IObjectMapper mapper,
        PermissionService permissionService)
    {
        _logger = logger;
        _authenticationDbContext = authenticationDbContext;
        _applicationDbContext = applicationDbContext;
        _mapper = mapper;
        _permissionService = permissionService;
    }


    public async Task<AcknowledgeViewModel> AddReaource(AppResourceModifyModel model)
    {
        try
        {
            var exists = await _authenticationDbContext.AppResources
                .AnyAsync(r => r.Url == model.Url).ConfigureAwait(false);
            if (exists)
            {
                return AcknowledgeViewModel.Error(messages: [ResourcesKeys.RESOURCE_ALREADY_EXISTS]);
            }

            var resource = new AppResource(model);
            var entity = await _authenticationDbContext.AppResources.AddAsync(resource);

            var adminRole = await _authenticationDbContext.AppRoles
                .FirstOrDefaultAsync(r => r.Name == Roles.ADMIN);

            var adminAcl = entity.Entity.AccessControlEntries
                ?.FirstOrDefault(a => a.PermissionPattern == "*");

            if (adminRole != null && adminAcl != null)
            {
                adminRole.AddAcl(adminAcl);
            }

            _ = await _authenticationDbContext.SaveChangesAsync();

            if (model.ProbgateForAllUsers)
            {
                var acl = entity.Entity.AccessControlEntries
                    ?.FirstOrDefault(a => string.Equals(a.PermissionPattern, model.ProbgatePermissionPattern, StringComparison.OrdinalIgnoreCase));

                if (acl != null)
                {
                    _ = await ProbgateResourceToUserAsync(_authenticationDbContext.Database.GetDbConnection(), acl.Id);
                }
            }

            _permissionService.InvalidateAllAclCache();

            return new()
            {
                IsSuccess = true,
                StatusCode = 200,
                Messages = { ResourcesKeys.DATA_SAVE_SUCCESS },
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding resource {Url}", model?.Url);
            return new()
            {
                IsSuccess = false,
                StatusCode = 500,
                Messages = { ResourcesKeys.DATA_SAVE_ERROR },
            };
        }
    }

    public record AssignResourceToUserRequest(string ResourceUrl, Guid UserId, string AccessPermissionPatterns);

    public async Task<AcknowledgeViewModel> AssignResourceToUser(AssignResourceToUserRequest request)
    {
        try
        {
            var resource = await _authenticationDbContext.AppResources
                .FirstOrDefaultAsync(r => r.Url == request.ResourceUrl).ConfigureAwait(false);
            if (resource == null)
            {
                _logger.LogInformation("Resource does not exist. Url: {Url}, UserId: {UserId}, AccessPermissionPatterns: {AccessPermissionPatterns}", request.ResourceUrl, request.UserId, request.AccessPermissionPatterns);
                return AcknowledgeViewModel.Error(messages: [ResourcesKeys.ITEM_NOT_FOUND]);
            }

            var user = await _authenticationDbContext.AppUsers.FindAsync(request.UserId).ConfigureAwait(false);
            if (user == null)
            {
                _logger.LogInformation("User does not exist. Url: {Url}, UserId: {UserId}, AccessPermissionPatterns: {AccessPermissionPatterns}", request.ResourceUrl, request.UserId, request.AccessPermissionPatterns);
                return AcknowledgeViewModel.Error(messages: [ResourcesKeys.ITEM_NOT_FOUND]);
            }

            var acl = await _authenticationDbContext.AccessControlEntries
                .FirstOrDefaultAsync(a => a.ResourceId == resource.Id && a.PermissionPattern == request.AccessPermissionPatterns)
                .ConfigureAwait(false);

            if (acl == null)
            {
                _logger.LogInformation("Acl does not exist. Url: {Url}, UserId: {UserId}, AccessPermissionPatterns: {AccessPermissionPatterns}", request.ResourceUrl, request.UserId, request.AccessPermissionPatterns);
                return AcknowledgeViewModel.Error(messages: [ResourcesKeys.ITEM_NOT_FOUND]);
            }

            const string sql = """
                IF NOT EXISTS (
                    SELECT 1 FROM AppUserAccessControlEntries
                    WHERE AccessControlEntriesId = @AccessControlEntriesId AND AppUsersId = @AppUsersId
                )
                INSERT INTO AppUserAccessControlEntries (AccessControlEntriesId, AppUsersId)
                VALUES (@AccessControlEntriesId, @AppUsersId)
                """;

            // Do NOT dispose EF Core's owned DbConnection
            var connection = _authenticationDbContext.Database.GetDbConnection();
            var shouldClose = connection.State != ConnectionState.Open;
            if (shouldClose)
                await connection.OpenAsync().ConfigureAwait(false);

            try
            {
                await connection.ExecuteAsync(sql, new { AccessControlEntriesId = acl.Id, AppUsersId = user.Id }).ConfigureAwait(false);
            }
            finally
            {
                if (shouldClose && connection.State == ConnectionState.Open)
                    await connection.CloseAsync().ConfigureAwait(false);
            }

            _permissionService.InvalidateUserAclCache(user.Id);

            return new()
            {
                IsSuccess = true,
                StatusCode = 200,
                Messages = { ResourcesKeys.DATA_SAVE_SUCCESS },
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error assigning resource {Url} to user {UserId}", request?.ResourceUrl, request?.UserId);
            return AcknowledgeViewModel.Error(messages: [ResourcesKeys.DATA_SAVE_ERROR]);
        }
    }

    private static async Task<bool> ProbgateResourceToUserAsync(DbConnection connection, Guid aclId)
    {
        const string sql = """
            INSERT INTO AppUserAccessControlEntries (AccessControlEntriesId, AppUsersId)
            SELECT DISTINCT @AccessControlEntriesId, u.Id
            FROM AppUsers u
            WHERE u.IsDeleted = 0
              AND NOT EXISTS (
                  SELECT 1 FROM AppUserAccessControlEntries existing
                  WHERE existing.AccessControlEntriesId = @AccessControlEntriesId AND existing.AppUsersId = u.Id
              )
            """;

        var shouldClose = connection.State != ConnectionState.Open;
        if (shouldClose)
            await connection.OpenAsync().ConfigureAwait(false);

        try
        {
            var saved = await connection.ExecuteAsync(sql, new { AccessControlEntriesId = aclId }).ConfigureAwait(false);
            return saved > 0;
        }
        finally
        {
            if (shouldClose && connection.State == ConnectionState.Open)
                await connection.CloseAsync().ConfigureAwait(false);
        }
    }


    public async Task<ResultViewModel<List<AppResourceReadModel>>> GetResources()
    {
        try
        {
            var resources = await _authenticationDbContext.AppResources
                .Include(r => r.AccessControlEntries)
                .ToListAsync();

            return new ResultViewModel<List<AppResourceReadModel>>
            {
                IsSuccess = true,
                StatusCode = 200,
                Data = _mapper.Map<List<AppResourceReadModel>>(resources)
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting resources");
            return ResultViewModel<List<AppResourceReadModel>>.Error(messages: [ResourcesKeys.DATA_READ_ERROR]);
        }
    }

    public async Task<ResultViewModel<List<Mma.Core.Models.Account.PermissionAuditLog>>> GetAuditLogsAsync(
        int pageNumber = 1,
        int pageSize = 25,
        Guid? userId = null,
        bool? isGranted = null,
        System.Threading.CancellationToken cancellationToken = default)
    {
        try
        {
            var query = _authenticationDbContext.PermissionAuditLogs.AsNoTracking().AsQueryable();

            if (userId.HasValue && userId.Value != Guid.Empty)
            {
                query = query.Where(l => l.UserId == userId.Value);
            }

            if (isGranted.HasValue)
            {
                query = query.Where(l => l.IsGranted == isGranted.Value);
            }

            var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);
            var items = await query
                .OrderByDescending(l => l.CreatedAt)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            return new ResultViewModel<List<Mma.Core.Models.Account.PermissionAuditLog>>
            {
                IsSuccess = true,
                StatusCode = 200,
                Total = total,
                PageNumber = pageNumber,
                PageSize = pageSize,
                Data = items
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving permission audit logs");
            return ResultViewModel<List<Mma.Core.Models.Account.PermissionAuditLog>>.Error(messages: [ResourcesKeys.DATA_READ_ERROR]);
        }
    }

}