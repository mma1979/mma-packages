# Changelog

All notable changes to `my-packages` (`Mma.*`) are documented in this file.

## [11.2.0] - 2026-12-15

### Added
- `Mma.AI`: Added `Microsoft.Extensions.VectorData.Abstractions` `11.1.0`, `MmaVectorDocument`, and strict tenant-isolated `InMemoryVectorSearchStore` (`IMmaVectorSearchStore`) with `<IsTrimmable>true</IsTrimmable>`.
- `Mma.Common`: Added `ITenantContext` / `AmbientTenantContext` (AsyncLocal-backed multi-tenancy) and host-agnostic `ICurrentUserProvider`.
- Verified 43/43 Release NUnit 5 tests across all 16 packages.

## [11.1.0] - 2026-12-15

### Added
- **`Mma.AI` (New Package):** Provider-agnostic AI/LLM, structured JSON output (`CompleteStructuredAsync<T>`), embeddings (`EmbedAsync`), and OpenTelemetry GenAI pipeline built on `Microsoft.Extensions.AI` `11.1.0` with fail-closed sensitive-data logging.
- `Mma.Common` & `Mma.AspNetCore`: Added `Unauthorized`, `Forbidden`, and `TooManyRequests` to `ErrorType`/`Error`/`CustomResults` with RFC 9110/9457 type URIs, and upgraded `GlobalExceptionHandler` to `IProblemDetailsService` + `application/problem+json`.
- Enabled SourceLink (`PublishRepositoryUrl`, `EmbedUntrackedSources`), core XML docs, and 16/16 package test coverage (42 NUnit 5 tests).

### Fixed & Changed
- `Mma.AspNetCore`: Allowlisted `/openapi` in `JwtAuthenticationMiddleware.IsAllowedPath` so native `.NET 11` `/openapi/v1.json` is not blocked with `401`, and mapped `ErrorType.Problem` → `400` in `CustomResults`.
- `Mma.RestClient`: Made `RestHelper` truly async (`ExecuteAsync<T>`) with proper client disposal, `System.Text.Json`, and PII-free exception messages; fixed `AddSysSettingsHelper` DI capture.
- `Mma.Caching`: Fixed `AddMemoryCacheService` default lifetime to `Singleton` (enabling cross-request `Clear(pattern)`), migrated `RedisCacheService` to `System.Text.Json`, and dropped `Newtonsoft.Json`.
- `Mma.ML`: Marked legacy `MLHelper` `[Obsolete]` in favor of `Mma.AI`.
- CI: Updated `.github/workflows/publish-packages.yml` to `.NET 11` SDK (`11.0.x`).

## [11.0.0] - 2026-12-14
- Upgraded all 15 `Mma.*` packages to `net11.0` and `NUnit` `5.0.0`.
- Added native OpenAPI (`ConfigureOpenApi` / `UseOpenApiDevelopment`), `System.Text.Json` defaults in `AddMmaApiControllers`, `Result<T>` / `PagedResult<T>` / `SafeQueryableExtensions`, and decoupled `Mma.Core` from `Microsoft.AspNetCore.App` (`FileUploadPayload`).
- Migrated NuGet publishing to OIDC Trusted Publishing (`NuGet/login@v1`).

## [10.1.0] - 2026-12-08

### Security & Fixes
- `Mma.Common`: Upgraded `EncryptionHelper` to authenticated `AesGcm` (`v2:` prefix) with PBKDF2-SHA256, random 96-bit nonces, and cached configuration (preserving legacy `v1` decryption fallback).
- `Mma.Storage.Minio` & `Mma.AspNetCore`: Hardened `AttachmentsService` and `AttachmentController` with `Guid.CreateVersion7()` filenames, extension allowlists, path containment checks, and a 20 MB upload limit.
- `Mma.Services`: Fixed JWE refresh token validation (`JsonWebTokenHandler.ValidateTokenAsync`, `jti` persistence) and replaced concurrent `DbContext` `Task.WhenAll` in `LocalizationService` with batched queries.
- `Mma.AspNetCore`: Deprecated `DatabaseMigrationsMiddleware` (guarded to run at most once) and restricted `SysSettingsController.GetValue` to the `PublicSettings` configuration section.
- `Mma.Email`: Removed `GC.Collect()` from `SmtpService` and honored `isHtml` in `SmtpService` and `ResendService`.
- `Mma.Caching`: Fixed `MemoryCacheService.Set` expiration and removed `BuildServiceProvider()` in `AddMemoryCacheService`.
- `Mma.EntityFramework`: Fixed `DataExtensions.ExecuteStoredProcedure` connection disposal, unified `SoftDeleteInterceptor` sync/async behavior without silent un-delete, and replaced `Ulid` with built-in .NET 10 `Guid.CreateVersion7()`.
- `Mma.Mapping.Mapster`: Isolated `TypeAdapterConfig` instance per DI container instead of mutating `TypeAdapterConfig.GlobalSettings`.

### Packaging & CI
- Enabled XML documentation generation (`GenerateDocumentationFile=true`) and `ContinuousIntegrationBuild` in CI.
- Added NuGet vulnerability audit gate and tagged build version propagation in `.github/workflows/publish-packages.yml`.

## [10.0.0] - 2026-12-04
- Initial .NET 10 GA release of all 15 `Mma.*` NuGet packages.
