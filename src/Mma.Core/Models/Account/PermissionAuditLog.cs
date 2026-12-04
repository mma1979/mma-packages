using System.ComponentModel.DataAnnotations;

namespace Mma.Core.Models.Account;

public class PermissionAuditLog
{
    [Key]
    public long Id { get; set; }

    [Required]
    public Guid UserId { get; set; }

    [Required]
    [MaxLength(100)]
    public string Resource { get; set; }

    [Required]
    [MaxLength(100)]
    public string Action { get; set; }

    [Required]
    public bool IsGranted { get; set; }

    [MaxLength(100)]
    public string DecisionReason { get; set; }

    [Required]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [MaxLength(50)]
    public string IpAddress { get; set; }

    [MaxLength(500)]
    public string UserAgent { get; set; }
}
