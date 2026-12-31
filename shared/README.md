# Shared libraries

The .NET code that every hub API needs: `identity/` and each app under `apps/`. It lives here once, so a fix reaches every
API and a new API starts from it instead of copying it.

There is one library per Clean Architecture layer, so no layer gets packages it shouldn't have:

| Your project | References | Which gives you |
| --- | --- | --- |
| `<App>.Domain` | `Shared.Domain` | `Result`, `Result<T>`, `Error`, `ErrorType`, `AuditableEntity`, `SystemIdentity`, and `HubClaims` (the names inside the access token). No packages |
| `<App>.Application` | `Shared.Application` | `ValidationBehavior` (runs the validators and returns a failed `Result`) and `IAuditUser` (who is saving) |
| `<App>.Infrastructure` | `Shared.Infrastructure` | `AuditInterceptor` and `ConfigureAudit()` for the audit columns, `AddDatabaseOptions()` (checks the connection string at startup), and `EnableNeonRetry()` (tries again while Neon wakes up) |
| `<App>.Api` | `Shared.Api` | `AddHubAuthentication()` (checks access tokens), `ToProblem()` (failed `Result` to `ProblemDetails`), `ListenPort` (Render's `PORT`), `AddRenderForwardedHeaders()`, `AddUiCorsOptions()` (checks the allowed web addresses at startup), and `MapHealthWithCommit()` (`GET /health` with the running commit) |

`Shared.Infrastructure` brings `Shared.Application`, and every library brings `Shared.Domain`. The types that came from
Conference in step 3 are listed in [contracts/shared-libraries.md](specs/001-common-libraries/contracts/shared-libraries.md), and
the access token is described in [identity's contract](../identity/specs/001-identity-api/contracts/access-token.md).

## What your API still registers itself

- **Validation:** `AddOpenBehavior(typeof(ValidationBehavior<,>))` where it adds MediatR.
- **Audit:** `AuditInterceptor` as scoped, an `IAuditUser`, and a `TimeProvider`. Then add the interceptor to the `DbContext`
  options (`AddInterceptors`). Without that last part, nothing fills the audit columns.
- **Sign-in:** call `AddHubAuthentication(configuration, "<app>")`, then `AddAuthorization` with your own policies.
  `RequireRole` sees only the person's role in your app (the claim `role.<app>`). Someone without one gets 403.
- **Database:** call `AddDatabaseOptions(configuration)`, and read the connection string from `IOptions<DatabaseOptions>`. In
  `UseNpgsql`, call `npgsql.EnableNeonRetry()`.
- **Health:** call `AddHealthChecks()`, and `app.MapHealthWithCommit()`. Don't add a database check: every call would wake Neon.
- **CORS:** call `AddUiCorsOptions(configuration)`, then define your own policy named `UiCorsOptions.PolicyName`, because the
  methods and headers a browser may send differ per app.
- **Proxy headers:** call `AddRenderForwardedHeaders()`, and put `app.UseForwardedHeaders()` first in the pipeline.

Conference is the working example: [Program.cs](../apps/conference/Conference.Api/Program.cs) and
[DependencyInjection.cs](../apps/conference/Conference.Infrastructure/DependencyInjection.cs). The exception is sign-in: until it
switches over later in step 4, Conference still makes and checks its own tokens.

| Setting | The app doesn't start when |
| --- | --- |
| `HubToken:Issuer` | It is blank. Each environment has its own value (`arbc-hub-dev` locally), so they refuse each other's tokens |
| `HubToken:PublicKeys` | The list is empty, or an entry isn't an RSA public key of at least 2048 bits. It is Base64 of the SubjectPublicKeyInfo form, and not secret. A private key is refused too, and the message never shows the value |
| `ConnectionStrings:Default` | It is missing, unreadable, or doesn't require encryption. The message never shows the value |
| `Cors:AllowedOrigins` | An entry is more than scheme, host and port, or has a wildcard. Outside Development, also when the list is empty or an entry uses `http` |
| `PORT` | It is set, but isn't a whole number from 1 to 65535 |

## What doesn't belong here

- Anything only one app needs, or a rule that belongs to one app. Move code here when a second API needs it.
- A reference to an app. A test fails if a shared library gets one.
- Packages in `Shared.Domain`. A test checks this too, because every app's Domain project would inherit them.
- Anything that makes tokens. Only identity does that, and only identity has the private key.

## Build and test

Open [shared.slnf](shared.slnf) to work on these projects alone. From the repository root:

```powershell
dotnet test shared/shared.slnf   # no Docker needed
```

A change here affects every API, so also run the tests of each API that uses it. CI does the same on every pull request:
`shared-ci.yml` runs the tests above, and each API's own workflow runs too.
