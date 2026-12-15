# Migration Guide: `Mma.*` v10 → v11.0.0

## Breaking Changes & Upgrade Steps

### 1. `Mma.Core` Decoupled from `Microsoft.AspNetCore.App`
- `UploadFileRequest.File` now uses `FileUploadPayload` (`FileName`, `ContentType`, `Length`, `Func<Stream> OpenReadStream`) instead of `Microsoft.AspNetCore.Http.IFormFile`.
- `Mma.Core` now compiles with `<Nullable>enable</Nullable>` and zero `ASP.NET Core` host references.
- **Before (v10):**
  ```csharp
  new UploadFileRequest { File = formFile }
  ```
- **After (v11):**
  ```csharp
  new UploadFileRequest
  {
      File = new FileUploadPayload(formFile.FileName, formFile.ContentType, formFile.Length, formFile.OpenReadStream)
  }
  ```

### 2. `MinioService` Constructor Cleanup
- Removed unused `ApplicationDbContext` and `AuthenticationDbContext` parameters from `MinioService`:
  - **Before (v10):** `new MinioService(dbContext, configuration, logger, authContext)`
  - **After (v11):** `new MinioService(configuration, logger)`

### 3. `System.Text.Json` Default & Native `.NET 10` OpenAPI
- `AddMmaApiControllers()` now configures `System.Text.Json` (`CamelCase`, `ReferenceHandler.IgnoreCycles`, `WhenWritingNull`) instead of `Newtonsoft.Json`.
- Use `builder.ConfigureOpenApi()` + `app.UseOpenApiDevelopment(!builder.Environment.IsProduction())` to serve native `.NET 10` OpenAPI at `/openapi/v1.json` with Scalar UI. (Legacy `ConfigureSwagger` / `UseDevelopment` remain available during transition.)

### 4. `Result<T>` + `PagedResult<T>` + Safe Allow-Listed Filtering
- `BaseController` now provides `ToActionResult(Result)` and `ToActionResult<T>(Result<T>)` mapping failures directly to RFC 9457 `ProblemDetails`.
- Prefer `SafeQueryableExtensions.ApplySafeFilters(filters, allowedFields)` and `ApplySafeOrderBy(field, desc, allowedFields)` over raw `System.Linq.Dynamic.Core` string predicates.
