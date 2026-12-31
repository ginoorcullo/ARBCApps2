# Contract: Settings

**Feature**: [../spec.md](../spec.md) (FR-028, FR-029, FR-044, FR-045) | Research R2, R3, R6

**No value in this file is real.** Locally, settings go in `dotnet user-secrets`; on Render, in environment variables, with `__`
for nesting. A required setting that is missing or invalid stops the service at startup. The message names the setting and never
shows a secret.

## Every API: `HubToken` (from `Shared.Api`)

| Setting | Required | Value | The API doesn't start when |
| --- | --- | --- | --- |
| `HubToken:Issuer` | Yes | `arbc-hub-dev` locally, `arbc-hub-test` on the testing services. Production gets `arbc-hub` at cutover | It is blank |
| `HubToken:PublicKeys:0`, `:1` … | Yes | Public key: Base64 of its standard form (SubjectPublicKeyInfo). Not a secret | The list is empty, or an entry isn't an RSA public key of at least 2048 bits. An entry that is a **private** key is refused too |

## Identity

| Setting | Required | Value |
| --- | --- | --- |
| `ConnectionStrings:Default` | Yes | Database `identity`, role `identity_app`, pooled, ending in `SSL Mode=VerifyFull;Channel Binding=Require` |
| `Auth:SigningKey` | Yes | **Secret.** RSA private key: Base64 of its PKCS#8 form, at least 2048 bits. Its public half must be in `HubToken:PublicKeys` |
| `Cors:AllowedOrigins:0` … | Outside Development | The hub's web addresses |
| `Auth:AccessTokenMinutes`, `SessionDays`, `MaxFailedSignIns`, `LockoutMinutes`, `ResetCodeMinutes`, `MaxResetCodesPerHour` | No | Defaults 15, 7, 5, 15, 30, 3, with Conference's allowed ranges |
| `BootstrapAdmin:*` | Only for `first-hub-admin` | `Username` alone for an existing account; plus `FirstName`, `LastName`, `Email` and `Password` for a new one |

`PORT` and `RENDER_GIT_COMMIT` are set by Render.

## Conference

| Setting | Change |
| --- | --- |
| `HubToken:Issuer`, `HubToken:PublicKeys` | New, as above |
| `Identity:BaseUrl` | New, required: identity's address. Must be `https` outside Development. The local address is in `appsettings.Development.json` |
| `Auth:*` | Removed. Delete `Auth__SigningKey` on Render only when going back is no longer needed (quickstart step 8) |
| `ConnectionStrings:Default` | On Render, switches to role `conference_app` after the walkthrough has passed |

## GitHub

New environment **`identity-hub`**, limited to tags matching `identity-migrate-*`:

| Name | Kind | Value |
| --- | --- | --- |
| `NEON_DIRECT_DATABASE_URL` | Secret | Database `identity`, **direct** string, with the branch's existing role |
| `RENDER_DEPLOY_HOOK_URL` | Secret | Identity's deploy hook |
| `API_URL` | Variable | Identity's `https` address |

`conference-hub` stays as it is.
