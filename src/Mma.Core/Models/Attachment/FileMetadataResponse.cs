namespace Mma.Core.Models.Attachment;

public class FileMetadataResponse
{
    public Guid Id { get; set; }
    public string FileName { get; set; }
    public string ContentType { get; set; }
    public long Size { get; set; }
    public bool IsPublic { get; set; }
    public string PublicUrl { get; set; }
    public DateTime UploadedAt { get; set; }
}

public class UpdateFilePublicStatusRequest
{
    public bool IsPublic { get; set; }
}