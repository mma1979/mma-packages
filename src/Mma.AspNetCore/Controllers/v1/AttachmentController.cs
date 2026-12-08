using Mma.AspNetCore.Infrastructure.Attributes;

namespace Mma.AspNetCore.Controllers.v1;

[Route("api/v{version:apiVersion}/[controller]")]
[ApiVersion(1.0)]
[ApiController]
[ApiExplorerSettings(IgnoreApi = true)]
[Resource("attachment")]
public class AttachmentController : ControllerBase
{
    private readonly AttachmentsService _service;

    public string AttachmentPath { get; }
    public string DefaultImgName => "no-image.png";

    public AttachmentController(AttachmentsService service, IHostEnvironment env)
    {
        _service = service;
        AttachmentPath = Path.Combine(env.ContentRootPath, "wwwroot", "files");
    }

    // POST: api/Attachment/upload
    [HttpPost("upload"), RequestSizeLimit(20 * 1024 * 1024)]
    [RequiredPermission("Create")]
    public async Task<IActionResult> Upload([FromForm] IFormFile myFile)
    {
        var res = await _service.Upload(myFile);

        return Ok(res);
    }

    // POST: api/Attachment/UploadFile
    [HttpPost("UploadFile")]
    [RequiredPermission("Create")]
    public async Task<IActionResult> UploadFile(FileBase64 fileAttachment)
    {
        var res = await _service.SaveBase64(fileAttachment);

        return Ok(res);

    }

    // POST: api/Attachment/CKUpload
    [HttpPost("CKUpload"), RequestSizeLimit(20 * 1024 * 1024)]
    [RequiredPermission("Create")]
    public async Task<IActionResult> CKUpload()
    {
        if (Request.Form.Files.Count == 0)
        {
            return BadRequest(new { IsSuccess = false, Messages = new[] { "No file uploaded." } });
        }

        IFormFile fileAttachment = Request.Form.Files[0];
        string uri = HttpContext.Request.Scheme + "://" + HttpContext.Request.Host.Value;

        var res = await _service.CKUpload(fileAttachment, uri);

        return Ok(res);
    }

    // POST: api/Attachment/GetCKBrowse
    [HttpGet("GetCKBrowse")]
    [RequiredPermission("Read")]
    public IActionResult GetCKBrowse()
    {
        var list = _service.GetCKBrowse();

        return Ok(list);

    }

    // GET: api/Attachment/Files/2
    [HttpGet("Files/{id}")]
    [RequiredPermission("Read")]
    public IActionResult GetFiles(int id)
    {
        var attachment = _service.Find(id);
        var filePath = attachment == null ? DefaultImgName : attachment.FilePath;
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return NotFound();
        }

        var fullRoot = Path.GetFullPath(AttachmentPath);
        var fullTarget = Path.GetFullPath(Path.Combine(fullRoot, filePath));
        if (!fullTarget.StartsWith(fullRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest(new { IsSuccess = false, Messages = new[] { "Invalid file path" } });
        }

        if (!System.IO.File.Exists(fullTarget))
        {
            return NotFound();
        }

        var contentType = attachment == null
            ? GetContentType(filePath)
            : attachment.ContentType ?? GetContentType(filePath);

        return PhysicalFile(fullTarget, contentType);
    }

    // GET: api/Attachment/Files/Images/Default
    [HttpGet("Files/Images/{*imgName}")]
    [RequiredPermission("Read")]
    public async Task<IActionResult> GetImageByNameAsync(string imgName)
    {
        if (string.IsNullOrWhiteSpace(imgName) || imgName.Equals("null", StringComparison.OrdinalIgnoreCase))
        {
            imgName = "default";
        }

        var safeFileName = imgName.Equals("default", StringComparison.OrdinalIgnoreCase)
            ? DefaultImgName
            : Path.GetFileName(imgName);

        if (string.IsNullOrWhiteSpace(safeFileName) || safeFileName.Contains(".."))
        {
            return BadRequest(new { IsSuccess = false, Messages = new[] { "Invalid file name" } });
        }

        var fullRoot = Path.GetFullPath(AttachmentPath);
        var fullTarget = Path.GetFullPath(Path.Combine(fullRoot, safeFileName));
        if (!fullTarget.StartsWith(fullRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest(new { IsSuccess = false, Messages = new[] { "Invalid file path" } });
        }

        if (!System.IO.File.Exists(fullTarget))
        {
            return NotFound();
        }

        var contentType = GetContentType(safeFileName);
        var file = await System.IO.File.ReadAllBytesAsync(fullTarget);

        return File(file, contentType);
    }

    private string GetContentType(string fileName)
    {

        new FileExtensionContentTypeProvider().TryGetContentType(fileName, out string contentType);
        return contentType ?? "application/octet-stream";
    }

}
