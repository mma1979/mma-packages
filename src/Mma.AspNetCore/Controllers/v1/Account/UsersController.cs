using Microsoft.AspNetCore.Mvc;
using Mma.AspNetCore.Infrastructure.Attributes;
using Mma.Core.Models;
using Mma.Core.Models.Account;
using Mma.Core.Models.Identity.AppUser;
using Mma.Services.Account;

namespace Mma.AspNetCore.Controllers.v1.Account;

[Route("api/v{version:apiVersion}/[controller]")]
[ApiVersion(1.0)]
[ApiController]
[Resource("users")]
public class UsersController : BaseController
{
    private readonly UserService _userService;
    private readonly Mma.AspNetCore.Services.Translator _translator;
    private readonly ILogger<UsersController> _logger;

    public UsersController(UserService userService, Mma.AspNetCore.Services.Translator translator, ILogger<UsersController> logger) : base(translator)
    {
        _userService = userService;
        _translator = translator;
        _logger = logger;
    }

    [HttpGet]
    [RequiredPermission("Read")]
    public async Task<IActionResult> GetAll([FromQuery] QueryViewModel query, CancellationToken cancellationToken)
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
            var data = await _userService.GetAll(query);
            data.Messages = data.Messages.Select(m => _translator.Translate(m, Language)).ToList();
            if (data.IsSuccess)
                return Ok(data);

            return BadRequest(data);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting users");
            return BadRequest(new { IsSuccess = false, StatusCode = 500 });
        }
    }

    [HttpPost("{id}/roles")]
    [RequiredPermission("Update")]
    public async Task<IActionResult> UpdateRoles(Guid id, [FromBody] List<string> roleNames, CancellationToken cancellationToken)
    {
        try
        {
            var data = await _userService.UpdateRoles(id, roleNames);
            data.Messages = data.Messages.Select(m => _translator.Translate(m, Language)).ToList();
            if (data.IsSuccess)
                return Ok(data);

            return BadRequest(data);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating roles for user {UserId}", id);
            return BadRequest(new { IsSuccess = false, StatusCode = 500 });
        }
    }

    [HttpPut("{id}/status")]
    [RequiredPermission("Update")]
    public async Task<IActionResult> ToggleStatus(Guid id, [FromQuery] bool enabled, CancellationToken cancellationToken)
    {
        try
        {
            var data = await _userService.ToggleStatus(id, enabled);
            data.Messages = data.Messages.Select(m => _translator.Translate(m, Language)).ToList();
            if (data.IsSuccess)
                return Ok(data);

            return BadRequest(data);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error toggling status for user {UserId}", id);
            return BadRequest(new { IsSuccess = false, StatusCode = 500 });
        }
    }

    [HttpPost]
    [RequiredPermission("Create")]
    public async Task<IActionResult> CreateUser([FromBody] CreateUserDto model, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
            return BadRequest(new { IsSuccess = false, Messages = new[] { _translator.Translate("RequestCanceled", Language) } });

        try
        {
            var data = await _userService.Create(model);
            data.Messages = data.Messages.Select(m => _translator.Translate(m, Language)).ToList();
            if (data.IsSuccess)
                return Ok(data);

            return BadRequest(data);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating user");
            return BadRequest(new { IsSuccess = false, StatusCode = 500 });
        }
    }
}
