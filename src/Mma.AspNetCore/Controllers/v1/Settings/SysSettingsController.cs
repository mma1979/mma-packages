using Mma.AspNetCore.Infrastructure.Attributes;

namespace Mma.AspNetCore.Controllers.v1.Settings;

[Route("api/v{version:apiVersion}/[controller]")]
[ApiVersion(1.0)]
[ApiController]
[Resource("syssettings")]
public class SysSettingsController : ControllerBase
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<SysSettingsController> _logger;

    public SysSettingsController(IConfiguration configuration, ILogger<SysSettingsController> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    [HttpGet("GetValue/{key}")]
    [RequiredPermission("Read")]
    public IActionResult GetValue(string key)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Contains(':') || key.Contains(".."))
        {
            return BadRequest();
        }

        try
        {
            var publicSection = _configuration.GetSection("PublicSettings");
            var section = publicSection.GetSection(key);
            if (!section.Exists())
            {
                return NotFound();
            }

            var res = section.Get<Dictionary<string, object>>() ?? new Dictionary<string, object> { [key] = section.Value ?? string.Empty };
            return Ok(res);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "{Timestamp} - {Method}({Key}) failed.", DateTime.UtcNow, nameof(GetValue), key);
            return BadRequest();
        }
    }

}