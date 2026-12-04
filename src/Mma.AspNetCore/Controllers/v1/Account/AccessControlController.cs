using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Mma.AspNetCore.Infrastructure.Attributes;
using Mma.Core.Consts;
using Mma.Services.Account;
using Mma.Core.Models.Identity.AppResource;

using static Mma.Services.Account.AccessControlService;

namespace Mma.AspNetCore.Controllers.v1.Account;

[Route("api/v{version:apiVersion}/[controller]")]
[ApiVersion(1.0)]
[ApiController]
[Resource("access-control")]
public class AccessControlController : BaseController
{
    private readonly Mma.AspNetCore.Services.Translator _translator;
    private readonly ILogger<AccessControlController> _logger;
    private readonly AccessControlService _accessControlService;
    private readonly PermissionService _permissionService;
    public AccessControlController(Mma.AspNetCore.Services.Translator translator, ILogger<AccessControlController> logger, AccessControlService accessControlService, PermissionService permissionService) : base(translator)
    {
        _translator = translator;
        _logger = logger;
        _accessControlService = accessControlService;
        _permissionService = permissionService;
    }

    [HttpGet("me")]
    [AuthenticatedOnly]
    public async Task<IActionResult> GetMyPermissions(CancellationToken cancellationToken)
    {
        try
        {
            var userIdStr = User.FindFirstValue("Id");
            if (string.IsNullOrEmpty(userIdStr) || !Guid.TryParse(userIdStr, out Guid userId))
            {
                return Unauthorized();
            }

            var snapshot = await _permissionService.GetEffectivePermissionsAsync(userId);

            return Ok(new
            {
                IsSuccess = true,
                Data = new
                {
                    snapshot.UserId,
                    snapshot.IsSuperAdmin,
                    Permissions = snapshot.Permissions.Select(x => new
                    {
                        x.Resource,
                        x.Action,
                        Effect = x.Effect.ToString(),
                        x.ResourceInstanceId
                    })
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting user permissions");
            return StatusCode(500, new { IsSuccess = false, Messages = new[] { "INTERNAL_SERVER_ERROR" } });
        }
    }

    public sealed record EvaluateAclRequest(
        Guid UserId,
        string Resource,
        string[] Actions,
        Core.Enums.PermissionMatchMode MatchMode = Core.Enums.PermissionMatchMode.All,
        string ResourceInstanceId = null);

    [HttpPost("evaluate")]
    [RequiredPermission("Read")]
    public async Task<IActionResult> EvaluateAcl([FromBody] EvaluateAclRequest request, CancellationToken cancellationToken)
    {
        if (request == null || request.UserId == Guid.Empty || string.IsNullOrWhiteSpace(request.Resource))
        {
            return BadRequest(new { IsSuccess = false, Messages = new[] { "Invalid evaluation request" } });
        }

        var result = await _permissionService.EvaluateAsync(
            request.UserId,
            request.Resource,
            request.Actions ?? [],
            request.MatchMode,
            request.ResourceInstanceId);

        return Ok(new
        {
            IsSuccess = true,
            Data = result
        });
    }

    [HttpPost("add-resource")]
    [RequiredPermission("Create")]
    public async Task<IActionResult> PostAccessControl([FromBody] AppResourceModifyModel model, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return BadRequest(new
            {
                IsSuccess = false,
                Messages = new[] { _translator.Translate(ResourcesKeys.REQUEST_CANCELED, Language) }
            });
        }

        try
        {
            var data = await _accessControlService.AddReaource(model);
            data.Messages = [.. data.Messages.Select(m => _translator.Translate(m, Language))];

            if (data.IsSuccess)
                return Ok(data);

            return BadRequest(data);
        }
        catch (HttpException ex)
        {
            _logger.LogError(ex.Message, ex);
            return BadRequest(HandleHttpException(ex));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex.Message, ex);
            return BadRequest(new
            {
                IsSuccess = false,
                StatusCode = 500
            });
        }
    }

    [HttpPost("assign-resource-to-client")]
    [RequiredPermission("Create")]
    public async Task<IActionResult> AssignResourceToClient([FromBody] AssignResourceToUserRequest model, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return BadRequest(new
            {
                IsSuccess = false,
                Messages = new[] { _translator.Translate(ResourcesKeys.REQUEST_CANCELED, Language) }
            });
        }

        try
        {
            var data = await _accessControlService.AssignResourceToUser(model);
            data.Messages = [.. data.Messages.Select(m => _translator.Translate(m, Language))];

            if (data.IsSuccess)
                return Ok(data);

            return BadRequest(data);
        }
        catch (HttpException ex)
        {
            _logger.LogError(ex.Message, ex);
            return BadRequest(HandleHttpException(ex));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex.Message, ex);
            return BadRequest(new
            {
                IsSuccess = false,
                StatusCode = 500
            });
        }
    }
    [HttpGet("resources")]
    [RequiredPermission("Read")]
    public async Task<IActionResult> GetResources(CancellationToken cancellationToken)
    {
        try
        {
            var data = await _accessControlService.GetResources();
            data.Messages = data.Messages.Select(m => _translator.Translate(m, Language)).ToList();
            if (data.IsSuccess)
                return Ok(data);

            return BadRequest(data);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting resources");
            return BadRequest(new { IsSuccess = false, StatusCode = 500 });
        }
    }

    [HttpGet("audit-logs")]
    [RequiredPermission("Read")]
    public async Task<IActionResult> GetAuditLogs(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 25,
        [FromQuery] Guid? userId = null,
        [FromQuery] bool? isGranted = null,
        CancellationToken cancellationToken = default)
    {
        pageNumber = Math.Max(1, pageNumber);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var data = await _accessControlService.GetAuditLogsAsync(pageNumber, pageSize, userId, isGranted, cancellationToken);
        return Ok(data);
    }

}