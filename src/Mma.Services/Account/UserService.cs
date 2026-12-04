using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Mma.Common.Infrastructure;
using Mma.Core.Database.Identity;
using Mma.Core.Models;
using Mma.Core.Models.Account;
using Mma.Core.Models.Identity.AppUser;
using Mma.EntityFramework;
using System.Linq.Dynamic.Core;

namespace Mma.Services.Account;

public class UserService
{
    private readonly AuthenticationDbContext _context;
    private readonly UserManager<AppUser> _userManager;
    private readonly RoleManager<AppRole> _roleManager;
    private readonly ILogger<UserService> _logger;
    private readonly IObjectMapper _mapper;
    private readonly PasswordHasher _passwordHasher;
    private readonly PermissionService _permissionService;

    public UserService(
        AuthenticationDbContext context,
        UserManager<AppUser> userManager,
        RoleManager<AppRole> roleManager,
        ILogger<UserService> logger,
        IObjectMapper mapper,
        PasswordHasher passwordHasher,
        PermissionService permissionService)
    {
        _context = context;
        _userManager = userManager;
        _roleManager = roleManager;
        _logger = logger;
        _mapper = mapper;
        _passwordHasher = passwordHasher;
        _permissionService = permissionService;
    }

    public async Task<ResultViewModel<List<AppUserReadModel>>> GetAll(QueryViewModel query)
    {
        try
        {
            var data = query.ShowAll ?
                _context.AppUsers.IgnoreQueryFilters().AsQueryable() :
                _context.AppUsers.AsQueryable();

            if (!string.IsNullOrWhiteSpace(query.Filter))
            {
                var term = query.Filter.Trim();
                data = data.Where(u =>
                    (u.UserName != null && u.UserName.Contains(term)) ||
                    (u.Email != null && u.Email.Contains(term)) ||
                    (u.FullName != null && u.FullName.Contains(term)) ||
                    (u.PhoneNumber != null && u.PhoneNumber.Contains(term)));
            }

            // Allowlisted sorting (prevents Dynamic LINQ injection)
            var order = (query.Order ?? "CreatedDate Desc").Trim().ToLowerInvariant();
            data = order switch
            {
                "username" or "username asc" => data.OrderBy(u => u.UserName),
                "username desc" => data.OrderByDescending(u => u.UserName),
                "email" or "email asc" => data.OrderBy(u => u.Email),
                "email desc" => data.OrderByDescending(u => u.Email),
                "fullname" or "fullname asc" => data.OrderBy(u => u.FullName),
                "fullname desc" => data.OrderByDescending(u => u.FullName),
                "createddate" or "createddate asc" => data.OrderBy(u => u.CreatedDate),
                "id" or "id asc" => data.OrderBy(u => u.Id),
                "id desc" => data.OrderByDescending(u => u.Id),
                _ => data.OrderByDescending(u => u.CreatedDate)
            };

            var count = await data.CountAsync();
            var list = await data
                .Include(u => u.UserRoles)
                    .ThenInclude(ur => ur.AppRole)
                .Skip((query.PageNumber - 1) * query.PageSize)
                .Take(query.PageSize)
                .ToListAsync();

            var mappedList = _mapper.Map<List<AppUserReadModel>>(list);

            for (int i = 0; i < list.Count; i++)
            {
                mappedList[i].Roles = list[i].UserRoles?
                    .Where(ur => ur.IsDeleted != true && ur.AppRole != null && ur.AppRole.IsDeleted != true)
                    .Select(ur => ur.AppRole.Name)
                    .ToList() ?? [];
            }

            return new ResultViewModel<List<AppUserReadModel>>
            {
                IsSuccess = true,
                StatusCode = 200,
                Messages = { ResourcesKeys.DATA_LOAD_SUCCESS },
                Total = count,
                PageSize = query.PageSize,
                PageNumber = query.PageNumber,
                Data = mappedList
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting all users");
            return new ResultViewModel<List<AppUserReadModel>>
            {
                IsSuccess = false,
                StatusCode = 500,
                Messages = { ResourcesKeys.DATA_READ_ERROR }
            };
        }
    }

    public async Task<AcknowledgeViewModel> UpdateRoles(Guid userId, List<string> roleNames)
    {
        try
        {
            var user = await _userManager.FindByIdAsync(userId.ToString());
            if (user == null)
            {
                return AcknowledgeViewModel.Error(messages: [ResourcesKeys.USER_NOT_EXIST]);
            }

            var currentRoles = await _userManager.GetRolesAsync(user);
            var resultRemove = await _userManager.RemoveFromRolesAsync(user, currentRoles);
            if (!resultRemove.Succeeded)
            {
                return AcknowledgeViewModel.Error(messages: resultRemove.Errors.Select(e => e.Description).ToList());
            }

            var resultAdd = await _userManager.AddToRolesAsync(user, roleNames);
            if (!resultAdd.Succeeded)
            {
                return AcknowledgeViewModel.Error(messages: resultAdd.Errors.Select(e => e.Description).ToList());
            }

            _permissionService.InvalidateUserAclCache(userId);

            return AcknowledgeViewModel.Success(messages: [ResourcesKeys.DATA_MODIFY_SUCCESS]);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating user roles for {UserId}", userId);
            return AcknowledgeViewModel.Error(messages: [ResourcesKeys.DATA_SAVE_ERROR]);
        }
    }

    public async Task<AcknowledgeViewModel> ToggleStatus(Guid userId, bool enabled)
    {
        try
        {
            var user = await _userManager.FindByIdAsync(userId.ToString());
            if (user == null)
            {
                return AcknowledgeViewModel.Error(messages: [ResourcesKeys.USER_NOT_EXIST]);
            }

            if (enabled)
            {
                await _userManager.SetLockoutEndDateAsync(user, null);
            }
            else
            {
                await _userManager.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue);
            }

            return AcknowledgeViewModel.Success(messages: [ResourcesKeys.DATA_MODIFY_SUCCESS]);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error toggling user status for {UserId}", userId);
            return AcknowledgeViewModel.Error(messages: [ResourcesKeys.DATA_SAVE_ERROR]);
        }
    }

    public async Task<AcknowledgeViewModel> Create(CreateUserDto model)
    {
        try
        {
            var existingUser = await _userManager.FindByNameAsync(model.UserName);
            if (existingUser != null)
            {
                return AcknowledgeViewModel.Error(messages: [ResourcesKeys.USER_ALREADY_EXISTS]);
            }

            var user = new AppUser(new AppUserModifyModel
            {
                FullName = model.FullName,
                Email = model.Email,
                UserName = model.UserName,
                PhoneNumber = model.PhoneNumber,
                PasswordHash = _passwordHasher.Hash(model.Password)
            });

            var result = await _userManager.CreateAsync(user);
            if (!result.Succeeded)
            {
                return AcknowledgeViewModel.Error(messages: result.Errors.Select(e => e.Description).ToList());
            }

            if (model.Roles != null && model.Roles.Any())
            {
                var addRolesResult = await _userManager.AddToRolesAsync(user, model.Roles);
                if (!addRolesResult.Succeeded)
                {
                    return AcknowledgeViewModel.Error(messages: addRolesResult.Errors.Select(e => e.Description).ToList());
                }
            }

            return AcknowledgeViewModel.Success(messages: [ResourcesKeys.USER_CREATED_SUCCESS]);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating user {UserName}", model.UserName);
            return AcknowledgeViewModel.Error(messages: [ResourcesKeys.DATA_SAVE_ERROR]);
        }
    }
}
