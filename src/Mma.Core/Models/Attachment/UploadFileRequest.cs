using Microsoft.AspNetCore.Http;

using System.ComponentModel.DataAnnotations;

namespace Mma.Core.Models.Attachment;

public class UploadFileRequest
{
    [Required]
    public required IFormFile File { get; set; }

    public bool IsPublic { get; set; } = false;
    public bool ProcessImmediately { get; set; } = false;

    public Guid? CostCenterId { get; set; }
    public Guid? ExpenseTypeId { get; set; }

}