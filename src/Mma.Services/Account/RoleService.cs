using Mma.Core.Models.Identity.AppAccessControlEntry;

namespace Mma.Services.Account;

public class RoleService
{
    private readonly AuthenticationDbContext _context;
    private readonly ILogger<RoleService> _logger;
    private readonly ICacheService _cacheService;
    private readonly IObjectMapper _mapper;
    private readonly PermissionService _permissionService;

    public RoleService(AuthenticationDbContext context, ILogger<RoleService> logger, ICacheService cacheService, IObjectMapper mapper, PermissionService permissionService)
    {
        _context = context;
        _logger = logger;
        _cacheService = cacheService;
        _mapper = mapper;
        _permissionService = permissionService;
    }

    public async Task<ResultViewModel<List<AppRoleReadModel>>> All(QueryViewModel query)
    {
        var cacheKey = $"AppRole:GetAll_{query.GetHashCode()}".GetHashCode().ToString();
        try
        {
            var cached = _cacheService.Get<ResultViewModel<List<AppRoleReadModel>>>(cacheKey);

            if (cached != null)
            {
                return cached;
            }


            var data = query.ShowAll ?
            _context.Roles.IgnoreQueryFilters().AsQueryable() :
            _context.Roles.AsQueryable();

            if (!string.IsNullOrWhiteSpace(query.Filter))
            {
                var term = query.Filter.Trim();
                data = data.Where(r =>
                    (r.Name != null && r.Name.Contains(term)) ||
                    (r.NormalizedName != null && r.NormalizedName.Contains(term)));
            }

            // Allowlisted sorting (prevents Dynamic LINQ injection)
            var order = (query.Order ?? "Id Desc").Trim().ToLowerInvariant();
            data = order switch
            {
                "name" or "name asc" => data.OrderBy(r => r.Name),
                "name desc" => data.OrderByDescending(r => r.Name),
                "createddate" or "createddate asc" => data.OrderBy(r => r.CreatedDate),
                "createddate desc" => data.OrderByDescending(r => r.CreatedDate),
                "id" or "id asc" => data.OrderBy(r => r.Id),
                _ => data.OrderByDescending(r => r.Id)
            };

            var page = query.PageNumber <= 0 ? data :
                       data.Skip((query.PageNumber - 1) * query.PageSize)
                       .Take(query.PageSize);

            var count = await data.CountAsync();
            var list = await page
                .Include(r => r.AppUserRoles)
                .Include(r => r.AccessControlEntries)
                .ToListAsync();

            var mapped = _mapper.Map<List<AppRoleReadModel>>(list);
            for (int i = 0; i < list.Count; i++)
            {
                mapped[i].UserCount = list[i].AppUserRoles?.Count ?? 0;
                mapped[i].PermissionCount = list[i].AccessControlEntries?.Count ?? 0;
            }

            var result = new ResultViewModel<List<AppRoleReadModel>>
            {
                IsSuccess = true,
                StatusCode = 200,
                Messages = { ResourcesKeys.DATA_LOAD_SUCCESS },
                Total = count,
                PageSize = query.PageSize,
                PageNumber = query.PageNumber,
                Filter = query.Filter,
                Data = mapped
            };

            _cacheService.Set(cacheKey, result);

            return result;
        }
        catch (Exception ex)
        {

            _logger.LogError(ex.Message, ex);
            return new ResultViewModel<List<AppRoleReadModel>>
            {
                IsSuccess = false,
                StatusCode = 500,
                Messages = { ResourcesKeys.DATA_READ_ERROR },
                Filter = query.Filter,
                PageNumber = query.PageNumber,
                PageSize = query.PageSize,
            };
        }
    }

    public async Task<ResultViewModel<AppRoleModifyModel>> Find(Expression<Func<AppRole, bool>> predicate)
    {
        var cacheKey = $"AppRole:Find_{predicate.Body}".GetHashCode().ToString();
        try
        {
            var cached = _cacheService.Get<ResultViewModel<AppRoleModifyModel>>(cacheKey);

            if (cached != null)
            {
                return cached;
            }

            var data = await _context.Roles.SingleOrDefaultAsync(predicate);
            var result = new ResultViewModel<AppRoleModifyModel>
            {
                IsSuccess = true,
                StatusCode = 200,
                Messages = { ResourcesKeys.DATA_LOAD_SUCCESS },
                Data = _mapper.Map<AppRoleModifyModel>(data)
            };

            _cacheService.Set(cacheKey, result);

            return result;
        }
        catch (Exception ex)
        {

            _logger.LogError(ex.Message, ex);
            return new ResultViewModel<AppRoleModifyModel>
            {
                IsSuccess = false,
                StatusCode = 500,
                Messages = { ResourcesKeys.DATA_LOAD_ERROR },
            };
        }
    }
    public async Task<ResultViewModel<AppRoleModifyModel>> Find(Guid id)
    {
        var cacheKey = $"AppRole:Find_{id}".GetHashCode().ToString();
        try
        {

            var cached = _cacheService.Get<ResultViewModel<AppRoleModifyModel>>($"AppRole:Find_{id}");

            if (cached != null)
            {
                return cached;
            }

            var data = await _context.Roles.FindAsync(id);
            var result = new ResultViewModel<AppRoleModifyModel>
            {
                IsSuccess = true,
                StatusCode = 200,
                Messages = { ResourcesKeys.DATA_LOAD_SUCCESS },
                Data = _mapper.Map<AppRoleModifyModel>(data)
            };

            _cacheService.Set(cacheKey, result);

            return result;
        }
        catch (Exception ex)
        {

            _logger.LogError(ex.Message, ex);
            return new ResultViewModel<AppRoleModifyModel>
            {
                IsSuccess = false,
                StatusCode = 500,
                Messages = { ResourcesKeys.DATA_LOAD_ERROR },
            };
        }
    }


    public async Task<AcknowledgeViewModel> Add(AppRoleModifyModel model)
    {
        try
        {
            var Role = new AppRole(model);
            var entity = await _context.Roles.AddAsync(Role);
            _ = await _context.SaveChangesAsync();

            _cacheService.Clear("AppRole:");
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

            _logger.LogError(ex.Message, ex);
            return new()
            {
                IsSuccess = false,
                StatusCode = 500,
                Messages = { ResourcesKeys.DATA_SAVE_ERROR },
            };
        }
    }

    public async Task<AcknowledgeViewModel> Update(AppRoleModifyModel model)
    {
        try
        {
            var Role = await _context.Roles.FindAsync(model.Id);
            if (Role == null)
            {
                var exp = new KeyNotFoundException($"item number {model.Id} does not Exist");
                _logger.LogError(exp.Message, exp);
                return new()
                {
                    IsSuccess = false,
                    StatusCode = 500,
                    Messages = { ResourcesKeys.ITEM_NOT_FOUND },
                };
            }


            var entity = Role.Update(model);

            _ = await _context.SaveChangesAsync();

            _cacheService.Clear("AppRole:");
            _permissionService.InvalidateAllAclCache();

            return new()
            {
                IsSuccess = true,
                StatusCode = 200,
                Messages = { ResourcesKeys.DATA_MODIFY_SUCCESS }
            };

        }
        catch (Exception ex)
        {

            _logger.LogError(ex.Message, ex);
            return new()
            {
                IsSuccess = false,
                StatusCode = 500,
                Messages = { ResourcesKeys.DATA_SAVE_ERROR },
            };
        }
    }

    public async Task<AcknowledgeViewModel> Delete(Guid id)
    {
        try
        {
            var Role = await _context.Roles.FindAsync(id);
            if (Role == null)
            {
                var exp = new KeyNotFoundException($"item number {id} does not Exist");
                _logger.LogError(exp.Message, exp);
                return new()
                {
                    IsSuccess = false,
                    StatusCode = 500,
                    Messages = { ResourcesKeys.ITEM_NOT_FOUND },
                };
            }
            var entity = Role.Delete();
            _context.Entry(entity).State = EntityState.Deleted;
            _ = await _context.SaveChangesAsync();

            _cacheService.Clear("AppRole:");
            _permissionService.InvalidateAllAclCache();

            return new()
            {
                IsSuccess = true,
                StatusCode = 200,
                Messages = { ResourcesKeys.DATA_REMOVE_SUCCESS }
            };

        }
        catch (Exception ex)
        {

            _logger.LogError(ex.Message, ex);
            return new()
            {
                IsSuccess = false,
                StatusCode = 500,
                Messages = { ResourcesKeys.DATA_REMOVE_ERROR },
            };
        }
    }

    public async Task<ResultViewModel<List<AppAccessControlEntryReadModel>>> GetPermissions(Guid roleId)
    {
        try
        {
            var role = await _context.Roles
                .Include(r => r.AccessControlEntries)
                .ThenInclude(a => a.AppResource)
                .FirstOrDefaultAsync(r => r.Id == roleId);

            if (role == null)
            {
                return ResultViewModel<List<AppAccessControlEntryReadModel>>.Error(messages: [ResourcesKeys.ITEM_NOT_FOUND]);
            }

            var permissions = role.AccessControlEntries.ToList();
            return new ResultViewModel<List<AppAccessControlEntryReadModel>>
            {
                IsSuccess = true,
                StatusCode = 200,
                Data = _mapper.Map<List<AppAccessControlEntryReadModel>>(permissions)
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting permissions for role {RoleId}", roleId);
            return ResultViewModel<List<AppAccessControlEntryReadModel>>.Error(messages: [ResourcesKeys.DATA_READ_ERROR]);
        }
    }

    public async Task<AcknowledgeViewModel> UpdatePermissions(Guid roleId, List<Guid> aceIds)
    {
        try
        {
            var role = await _context.Roles
                .Include(r => r.AccessControlEntries)
                .FirstOrDefaultAsync(r => r.Id == roleId);

            if (role == null)
            {
                return AcknowledgeViewModel.Error(messages: [ResourcesKeys.ITEM_NOT_FOUND]);
            }

            // Clear current permissions
            role.AccessControlEntries.Clear();

            // Add new permissions
            var aces = await _context.AccessControlEntries
                .Where(a => aceIds.Contains(a.Id))
                .ToListAsync();

            foreach (var ace in aces)
            {
                role.AccessControlEntries.Add(ace);
            }

            await _context.SaveChangesAsync();
            _permissionService.InvalidateAllAclCache();

            return AcknowledgeViewModel.Success(messages: [ResourcesKeys.DATA_MODIFY_SUCCESS]);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating permissions for role {RoleId}", roleId);
            return AcknowledgeViewModel.Error(messages: [ResourcesKeys.DATA_SAVE_ERROR]);
        }
    }

}
