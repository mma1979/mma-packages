using Mma.Core.Models.Identity.AppAccessControlEntry;

namespace Mma.Core.Models.Identity.AppResource
{
    public partial class AppResourceReadModel
    {
        public string Url { get; set; }
        public string Description { get; set; }
        public ResourceTypes ResourceType { get; set; }
        public Guid Id { get; set; }
        public Guid? CreatedBy { get; set; }
        public DateTime? CreatedDate { get; set; }
        public Guid? ModifiedBy { get; set; }
        public DateTime? ModifiedDate { get; set; }
        public bool? IsDeleted { get; set; }
        public Guid? DeletedBy { get; set; }
        public DateTime? DeletedDate { get; set; }
        public List<AppAccessControlEntryReadModel> AccessControlEntries { get; set; } = new();
    }
}