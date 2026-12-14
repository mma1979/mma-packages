namespace Mma.Core.Models
{
    public class DeleteModel
    {
        public bool IsDeleted { get; init; }
        public Guid? DeletedBy { get; init; }
        public DateTime? DeletedDate { get; init; }
    }
}
