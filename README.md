# MMA .NET 11 Packages (`Mma.*`)

Modular, clean-architecture NuGet packages targeting `.NET 11` (`11.0.x`) powering [mma-cli](https://github.com/mma1979/mma-cli) and [mma-cli-templates](https://github.com/mma1979/mma-cli-templates).

## Packages

| Package | Purpose |
|---|---|
| `Mma.Common` | Primitives, `Result`/`Error`, `IObjectMapper`, encryption/password/wildcard helpers, pure BCL extensions |
| `Mma.Core` | Shared domain entities, constants, enums, models, FluentValidation validators |
| `Mma.Mapping.AutoMapper` | AutoMapper implementation of `IObjectMapper` + `MmaMappingProfile` (`AddMmaAutoMapper`) |
| `Mma.Mapping.Mapster` | Mapster implementation of `IObjectMapper` + `MmaMapsterConfig` (`AddMmaMapster`) |
| `Mma.EntityFramework` | Extensible `ApplicationDbContext` & `AuthenticationDbContext`, 20 entity configs, audit/soft-delete interceptors, value converters/generators |
| `Mma.Caching` | `ICacheService` with MemoryCache & Redis implementations |
| `Mma.Email` | `IEmailService` with SMTP (FluentEmail) & Resend implementations |
| `Mma.Sms` | `ISmsService` with SMS & WhatsApp implementations |
| `Mma.Storage.Minio` | MinIO object storage & `AttachmentsService` |
| `Mma.Payments.Stripe` | `StripePaymentService` & Stripe DTO models |
| `Mma.RestClient` | `RestHelper` & `AppSettingsHelper` |
| `Mma.AI` | Provider-agnostic AI/LLM, structured JSON outputs, embeddings, and OpenTelemetry GenAI (`Microsoft.Extensions.AI`) |
| `Mma.ML` | *(Obsolete)* Legacy ML.NET n-gram text helper (`MLHelper`) — prefer `Mma.AI` |
| `Mma.Services` | Identity/RBAC, Permissions, JWE tokens, Notifications, Localization (`AddMmaApplicationServices`) |
| `Mma.AspNetCore` | Middlewares, filters, attributes, SignalR hubs, startup extensions, and opt-in v1 API controllers (`AddMmaApiControllers`) |
| `Mma.Blazor` | Blazor/MVC localization components, FluentValidation integration, `NavigationManagerExtensions` |

## Build, Test & Pack

```powershell
dotnet build Mma.slnx -c Release
dotnet test Mma.slnx -c Release --no-build
dotnet pack Mma.slnx -c Release --no-build
```
