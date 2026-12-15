# Changelog

All notable changes to `my-packages` (`Mma.*`) are documented in this file.

## [11.0.1] - Unreleased (Wave 0 Stabilization)

### Fixes & CI
- `Mma.AspNetCore`: Allowlisted `/openapi` in `JwtAuthenticationMiddleware.IsAllowedPath` so native `.NET 11` `/openapi/v1.json` is not blocked with `401`.
- `Mma.AspNetCore`: Fixed `CustomResults.Problem` returning `500` instead of `400` for `ErrorType.Problem`.
- CI: Updated `.github/workflows/publish-packages.yml` to use `.NET 11` SDK (`11.0.x`).
- Docs: Synced `AGENTS.md`, `README.md`, `MIGRATION_V10_TO_V11.md`, and `SECURITY.md` to `.NET 11` / `NUnit 5`.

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
