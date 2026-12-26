# Contract: Settings of the new Conference service

**Feature**: [../spec.md](../spec.md) (FR-008, FR-013 to FR-017) | Research R6, R8 to R10, R13

The setting **names** are the same as in the old service, so the code doesn't change. The
**values** differ, and none of them is ever written in the repository. Render: environment
variables (`__` for nesting). Locally: `dotnet user-secrets` on `Conference.Api`.

## Render environment variables (new service)

| Variable | Required | Value for the new service | Differs from the old service because |
| --- | --- | --- | --- |
| `ConnectionStrings__Default` | Yes | Neon `conference-hub` branch, **pooled** string in .NET format (`Host=…`), ending in `SSL Mode=VerifyFull;Channel Binding=Require` | Branch copy, never production (FR-014) |
| `Auth__SigningKey` | Yes | New random key, at least 32 bytes, base64 (`openssl rand -base64 32`) | Each service accepts only its own access tokens (FR-016). Refresh tokens don't use this key; their copied rows are deleted on the branch (FR-021) |
| `Cors__AllowedOrigins__0` | Yes | `https://localhost:5173` for now; add hub web addresses as `__1`, `__2` … when they exist. The API refuses `http://` addresses outside Development | Hub web addresses only, not the Angular site (FR-017) |
| `PresentationStorage__AccountId` | Yes | Cloudflare account ID (same account): only the 32 characters, not the bucket's web address | — |
| `PresentationStorage__Bucket` | Yes | `conference-hub` | Own bucket (FR-015) |
| `PresentationStorage__AccessKeyId` | Yes | Key of an R2 token limited to `conference-hub` | Token can't reach the production bucket |
| `PresentationStorage__SecretAccessKey` | Yes | Secret of that token | Same |
| `PresentationStorage__ServiceUrl` | No | Leave unset (derived from the account ID) | — |
| `PORT` | Set by Render | — | — |
| `RENDER_GIT_COMMIT` | Set by Render | — | Read by `/health` as `X-App-Commit` |

Optional overrides keep their `appsettings.json` defaults unless set: `Queue__*`,
`QuestionSubmitLimits__*`, `Presentations__*`, and the other `Auth__*` values (issuer, audience,
token and lockout times).

Startup fails with a clear message if a required value is missing or invalid (existing
`ValidateOnStart` checks). That is the intended behaviour.

## Committed settings files

| File | Change |
| --- | --- |
| `Conference.Api/appsettings.json` | None. Every secret value stays empty |
| `Conference.Api/appsettings.Development.json` | `Cors:AllowedOrigins` changes from `http://localhost:4200` (Angular) to `http://localhost:5173` (Vite) |
| `Conference.Api/Properties/launchSettings.json` | None (local ports only) |

## Local development (user-secrets on `Conference.Api`)

| Key | Value |
| --- | --- |
| `ConnectionStrings:Default` | A local or personal Neon branch string. Never production |
| `Auth:SigningKey` | Any local random key |
| `PresentationStorage:*` | Optional in Development: unset means in-memory storage |

The project keeps its old `UserSecretsId`, so existing local secrets keep working.

## GitHub (migrate workflow)

Environment **`conference-hub`**: deployment rule "tags matching `conference-migrate-*`" only.

| Name | Kind | Value |
| --- | --- | --- |
| `NEON_DIRECT_DATABASE_URL` | Environment secret | `conference-hub` branch, **direct** string, as a `postgresql://…?sslmode=require` URI |
| `RENDER_DEPLOY_HOOK_URL` | Environment secret | The new Render service's deploy hook |
| `API_URL` | Environment variable | The new service's `https://….onrender.com` address (not secret) |

No production connection string, production bucket key or old deploy hook is stored anywhere
in the hub repository or its settings.
