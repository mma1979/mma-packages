# My Packages (`Mma.*`) — Agent Operating Guide

This repository contains the 16 packable `.NET 11` foundation NuGet libraries (`Mma.*`) consumed by `mma-cli-templates` solutions (`Mma.slnx`, central package management via `Directory.Packages.props`).

## Package Layers

- **Primitives & Domain:** `Mma.Common` → `Mma.Core`
- **Mapping (Dual Parity):** `Mma.Mapping.AutoMapper`, `Mma.Mapping.Mapster` (both implement `Mma.Common.Infrastructure.IObjectMapper`)
- **Data & Infra:** `Mma.EntityFramework`, `Mma.Caching`, `Mma.RestClient`, `Mma.Email`, `Mma.Sms`, `Mma.Storage.Minio`, `Mma.Payments.Stripe`, `Mma.AI` (`Microsoft.Extensions.AI`), `Mma.ML` (legacy)
- **Application & Hosting:** `Mma.Services` → `Mma.AspNetCore`, `Mma.Blazor`
- **Tests:** `tests/Mma.Packages.Tests` (NUnit 5)

## Non-Negotiable Invariants

1. **Mapper Decoupling:** `Mma.Services`, `Mma.Storage.Minio`, and `Mma.AspNetCore` must depend on `IObjectMapper`—never directly on `AutoMapper` or `Mapster`. Keep both mapping packages in parity.
2. **Deterministic Hashing Only:** Never use `string.GetHashCode()` for PINs, tokens, or cache keys (it is randomized per process in .NET). Use `StringExtensions.ToDeterministicHash()` / `SHA256.HashData`.
3. **No Sync-over-Async or Scoped Singleton Capture:** Never call `.Wait()` or `.Result` in constructors or request paths, and never capture a single `new` mutable service instance inside a `Scoped`/`Transient` DI factory.
4. **Fail-Closed Security & Tenant Isolation:** Preserve `PermissionMiddleware` fail-closed `403` behavior, `AesGcm` (`v2:`) + PBKDF2-SHA256 encryption (`EncryptionHelper`) and PBKDF2-SHA512 password hashing (`PasswordHasher`), path-traversal checks in `AttachmentsService`, and caller-isolated SignalR delivery.
5. **Verification:** Always run from the repository root (`d:\workspaces\my\my-packages`):
   ```powershell
   dotnet test Mma.slnx -c Release --nologo
   ```
