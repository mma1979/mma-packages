namespace Mma.Core.Database.Identity;

public class AppRoleClaim : IdentityRoleClaim<Guid>, IAuditEntity
{
    public Guid? CreatedBy { get; set; }
    public DateTime? CreatedDate { get; set; }
    public Guid? ModifiedBy { get; set; }
    public DateTime? ModifiedDate { get; set; }
    public bool? IsDeleted { get; set; }
    public Guid? DeletedBy { get; set; }
    public DateTime? DeletedDate { get; set; }
    public virtual AppRole AppRole { get; set; }
}
