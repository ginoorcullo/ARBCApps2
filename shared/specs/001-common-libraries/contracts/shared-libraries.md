# Contract: what the shared libraries offer

**Feature**: [../spec.md](../spec.md) (FR-005 to FR-010) | Research [R1 to R5](../research.md)

The public types an API may rely on. Changing one affects every API, so a breaking change updates all of them in the same PR.

## Who may reference what

| API layer | May reference | Gets |
| --- | --- | --- |
| `<App>.Domain` | `Shared.Domain` | No packages |
| `<App>.Application` | `Shared.Application` (brings `Shared.Domain`) | MediatR, FluentValidation |
| `<App>.Infrastructure` | `Shared.Infrastructure` (brings the two above) | EF Core with Npgsql |
| `<App>.Api` | `Shared.Api` (brings `Shared.Domain`) | ASP.NET Core only |

Shared projects never reference an app.

## `Shared.Domain`

| Type | Moved from | Change |
| --- | --- | --- |
| `Result`, `Result<T>` | `Conference.Domain/Common` | None |
| `Error`, `ErrorType` | `Conference.Domain/Common` | None |
| `AuditableEntity` | `Conference.Domain/Common` | None |
| `SystemIdentity` | `Conference.Domain/Common` | None |

## `Shared.Application`

| Type | Moved from | Change |
| --- | --- | --- |
| `ValidationBehavior<TRequest, TResponse>` | `Conference.Application/Behaviors` | None. Each app still registers it with `AddOpenBehavior` |
| `IAuditUser` | New | `Guid UserId { get; }`: the signed-in user's ID, or `SystemIdentity.Id` when nobody is signed in |

## `Shared.Infrastructure`

| Type | Moved from | Change |
| --- | --- | --- |
| `AuditInterceptor` | `Conference.Infrastructure/Persistence` | Takes `IAuditUser` instead of `ICurrentUser` |
| `AuditConfigurationExtensions.ConfigureAudit<T>()` | `Conference.Infrastructure/Persistence/Configurations` | Now `public` |
| `DatabaseOptions`, `DatabaseOptionsValidator` | `Conference.Infrastructure/Persistence` | None, including `RequiresEncryption` |
| `AddDatabaseOptions(IConfiguration)` | Lines from Conference's `AddInfrastructure` | Reads `ConnectionStrings:Default`; bad values stop the start |

An API that uses `AuditInterceptor` registers it as scoped, together with an `IAuditUser` and a `TimeProvider`.

## `Shared.Api`

| Type | Moved from | Change |
| --- | --- | --- |
| `ResultExtensions` (`ToProblem`, `StatusCodeFor`, `CodeExtension`) | `Conference.Api/Http` | None |
| `ListenPort.GetUrl(IConfiguration)` | `Conference.Api/Hosting` | None |
| `ForwardedHeadersSetup` (`AddRenderForwardedHeaders`, `ClientAddressHeader`) | `Conference.Api/RateLimiting` | None |
| `UiCorsOptions`, `UiCorsOptionsValidator` | `Conference.Api/Cors` | A neutral example address in one startup message |
| `AddUiCorsOptions(IConfiguration)` | Lines from Conference's `Program.cs` | Reads `Cors:AllowedOrigins`; bad values stop the start |

Each API still defines its own CORS policy (methods and headers) under `UiCorsOptions.PolicyName`, and still calls
`app.UseForwardedHeaders()` first in its pipeline.

## Settings

No setting is added, renamed or removed.

| Setting | Read by | Stops the start when |
| --- | --- | --- |
| `ConnectionStrings:Default` | `AddDatabaseOptions` | Missing, unreadable, or encryption isn't required. The value is never shown |
| `Cors:AllowedOrigins` | `AddUiCorsOptions` | An entry isn't a plain origin; outside Development also when the list is empty or an entry uses `http` |
| `PORT` | `ListenPort` | Set, but not a whole number from 1 to 65535 |
