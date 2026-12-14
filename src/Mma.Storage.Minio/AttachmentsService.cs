namespace Mma.Storage.Minio
{
    public class AttachmentsService
    {
        private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg", ".jpeg", ".png", ".gif", ".webp",
            ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".txt", ".csv"
        };

        private readonly ApplicationDbContext _context;
        private readonly IObjectMapper _mapper;
        public string WebRoot { get; }
        public AttachmentsService(ApplicationDbContext context, IHostEnvironment env, IObjectMapper mapper)
        {
            _context = context;
            _mapper = mapper;
            WebRoot = Path.Combine(env.ContentRootPath, "wwwroot", "files");
        }


        public AttachmentDto? Find(Guid id)
        {
            var entity = _context.Attachments.Find(id);
            return entity is null ? null : _mapper.Map<AttachmentDto>(entity);
        }

        public async Task<AttachmentDto?> FindAsync(Guid id, CancellationToken cancellationToken = default)
        {
            var entity = await _context.Attachments.FindAsync([id], cancellationToken);
            return entity is null ? null : _mapper.Map<AttachmentDto>(entity);
        }

        [Obsolete("Attachment uses Guid primary keys. Use Find(Guid) or FindAsync(Guid) instead.")]
        public AttachmentDto Find(int id)
        {
            throw new NotSupportedException("Attachment uses Guid primary keys. Use Find(Guid) instead.");
        }

        private static string BuildSafeFileName(string? originalFileName)
        {
            var ext = Path.GetExtension(Path.GetFileName(originalFileName ?? string.Empty));
            if (string.IsNullOrWhiteSpace(ext) || !AllowedExtensions.Contains(ext))
            {
                throw new InvalidOperationException($"File extension '{ext}' is not allowed.");
            }

            return $"{Guid.CreateVersion7():N}{ext.ToLowerInvariant()}";
        }

        private string EnsureContainedPath(params string[] relativeSegments)
        {
            var fullRoot = Path.GetFullPath(WebRoot);
            var target = Path.GetFullPath(Path.Combine([fullRoot, .. relativeSegments]));
            if (!target.StartsWith(fullRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                throw new UnauthorizedAccessException("Resolved file path escapes the attachment root directory.");
            }

            return target;
        }

        #region Upload

        public async Task<string> SaveBase64(FileBase64 formFile)
        {
            if (formFile.Length > 0)
            {
                var safeFileName = BuildSafeFileName(formFile.FileName);
                string folderPath = Path.Combine(DateTime.UtcNow.Year.ToString(), DateTime.UtcNow.Month.ToString());
                var targetDir = EnsureContainedPath(folderPath);
                Directory.CreateDirectory(targetDir);
                var targetFile = EnsureContainedPath(folderPath, safeFileName);
                var strdata = formFile.ContentDisposition.Substring(formFile.ContentDisposition.IndexOf(",", StringComparison.Ordinal) + 1);
                await File.WriteAllBytesAsync(targetFile, Convert.FromBase64String(strdata));
                return Path.Combine(folderPath, safeFileName).Replace("\\", "/");
            }
            return "";
        }

        public List<Tuple<string, string, string, DateTime>> GetCKBrowse()
        {
            List<Tuple<string, string, string, DateTime>> fileList = new List<Tuple<string, string, string, DateTime>>();

            var ckDir = EnsureContainedPath("CKFiles");
            if (!Directory.Exists(ckDir))
            {
                return fileList;
            }

            var files = Directory.GetFiles(ckDir).Select(x => "CKFiles/" + Path.GetFileName(x)).ToList();
            files.ForEach(x =>
            {
                var loadDate = File.GetLastWriteTime(EnsureContainedPath(x));
                fileList.Add(new Tuple<string, string, string, DateTime>(x, loadDate.ToLongDateString(), Path.GetFileName(x), loadDate));
            });

            fileList = fileList.OrderByDescending(x => x.Item4).ToList();
            return fileList;
        }

        public async Task<object> CKUpload(IFormFile file, string uri)
        {
            var safeFileName = BuildSafeFileName(file.FileName);
            var ckDir = EnsureContainedPath("CKFiles");
            Directory.CreateDirectory(ckDir);
            var path = EnsureContainedPath("CKFiles", safeFileName);

            await using (var stream = new FileStream(path, FileMode.Create, FileAccess.Write))
            {
                await file.CopyToAsync(stream);
            }
            return new
            {
                uploaded = 1,
                fileName = safeFileName,
                url = uri + "/CKFiles/" + safeFileName
            };
        }

        public async Task<string> Upload(IFormFile formFile)
        {
            if (formFile.Length <= 0) return "";

            var safeFileName = BuildSafeFileName(formFile.FileName);
            string folderPath = Path.Combine(DateTime.UtcNow.Year.ToString(), DateTime.UtcNow.Month.ToString());
            var targetDir = EnsureContainedPath(folderPath);
            Directory.CreateDirectory(targetDir);
            var targetFile = EnsureContainedPath(folderPath, safeFileName);
            await using (var stream = new FileStream(targetFile, FileMode.Create, FileAccess.Write))
            {
                await formFile.CopyToAsync(stream);
            }

            return Path.Combine(folderPath, safeFileName).Replace("\\", "/");
        }

        #endregion

    }
}
