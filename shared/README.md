# Shared libraries

The .NET code that every hub API needs: `identity/` and each app under `apps/`. It lives here once, so a fix reaches every
API and a new API starts from it instead of copying it.

There is one library per Clean Architecture layer, so no layer gets packages it shouldn't have:

| Your project | References | Which gives you |
| --- | --- | --- |
| `<App>.Domain` | `Shared.Domain` | `Result`, `Result<T>`, `Error`, `ErrorType`, `AuditableEntity`, `SystemIdentity`. No packages |
| `<App>.Application` | `Shared.Application` | `ValidationBehavior` (runs the validators and returns a failed `Result`) and `IAuditUser` (who is saving) |
| `<App>.Infrastructure` | `Shared.Infrastructure` | `AuditInterceptor` and `ConfigureAudit()` for the audit columns, and `AddDatabaseOptions()` (checks the connection string at startup) |
| `<App>.Api` | `Shared.Api` | `ToProblem()` (failed `Result` to `ProblemDetails`), `ListenPort` (Render's `PORT`), `AddRenderForwardedHeaders()`, and `AddUiCorsOptions()` (checks the allowed web addresses at startup) |

`Shared.Infrastructure` brings `Shared.Application`, and every library brings `Shared.Domain`. The full list of types is in
[contracts/shared-libraries.md](specs/001-common-libraries/contracts/shared-libraries.md).

## What your API still registers itself

- **Validation:** `AddOpenBehavior(typeof(ValidationBehavior<,>))` where it adds MediatR.
- **Audit:** `AuditInterceptor` as scoped, an `IAuditUser`, and a `TimeProvider`. Then add the interceptor to the `DbContext`
  options (`AddInterceptors`). Without that last part, nothing fills the audit columns.
- **Database:** call `AddDatabaseOptions(configuration)`, and read the connection string from `IOptions<DatabaseOptions>`.
- **CORS:** call `AddUiCorsOptions(configuration)`, then define your own policy named `UiCorsOptions.PolicyName`, because the
  methods and headers a browser may send differ per app.
- **Proxy headers:** call `AddRenderForwardedHeaders()`, and put `app.UseForwardedHeaders()` first in the pipeline.

Conference is the working example: [Program.cs](../apps/conference/Conference.Api/Program.cs) and
[DependencyInjection.cs](../apps/conference/Conference.Infrastructure/DependencyInjection.cs).

| Setting | The app doesn't start when |
| --- | --- |
| `ConnectionStrings:Default` | It is missing, unreadable, or doesn't require encryption. The message never shows the value |
| `Cors:AllowedOrigins` | An entry is more than scheme, host and port, or has a wildcard. Outside Development, also when the list is empty or an entry uses `http` |
| `PORT` | It is set, but isn't a whole number from 1 to 65535 |

## What doesn't belong here

- Anything only one app needs, or a rule that belongs to one app. Move code here when a second API needs it.
- A reference to an app. A test fails if a shared library gets one.
- Packages in `Shared.Domain`. A test checks this too, because every app's Domain project would inherit them.

The setup that checks sign-in tokens (JWT) comes here with migration step 4, when identity starts signing them.

## Build and test

Open [shared.slnf](shared.slnf) to work on these projects alone. From the repository root:

```powershell
dotnet test shared/shared.slnf   # no Docker needed
```

A change here affects every API, so also run the tests of each API that uses it. CI does the same on every pull request:
`shared-ci.yml` runs the tests above, and each API's own workflow runs too.
