namespace Mma.Core.Models.Attachment;

public sealed record FileUploadPayload(
    string FileName,
    string ContentType,
    long Length,
    Func<Stream> OpenReadStream);
