# Identity

The hub's sign-in. Each person has one account with a role per app, and this is the only service that knows passwords and
makes access tokens. It signs them with a private key (RS256). Every app only checks them, with the public key, through
`AddHubAuthentication` from `shared/`.

**What works today:** signing in with email or username, sessions of up to 7 days with renewals that work once, lockout after
five wrong passwords, seeing your own profile and roles, changing a password, resetting it with a one-time code, and creating
the first hub admin. A hub admin can create accounts, give, change and take away roles, turn an account off and on, and hand
over a reset code. There is always at least one hub admin left.

It is hosted for testing, with a copy of Conference's accounts. Conference's code has no sign-in of its own any more and accepts
these tokens; its testing service switches over with its next release. Real users stay on the old service until cutover.

## Layout

```text
Identity.Domain/          accounts, roles, sessions and reset codes, with their rules
Identity.Application/     use cases (MediatR commands and queries, validators)
Identity.Infrastructure/  EF Core, migrations, password hashing, token signing
Identity.Api/             controllers, startup, the two setup commands; Dockerfile and Identity.Api.http
tests/
  Identity.UnitTests/         domain and application tests, no Docker
  Identity.IntegrationTests/  database, infrastructure and API tests, needs Docker
tools/                    scripts the owner or a developer runs by hand
identity.slnf             solution filter: open this to work on identity only
specs/                    feature specs, starting with 001-identity-api
```

Addresses start with `/api/identity/`, and the health check is `/health`. The list is in
[contracts/http-api.md](specs/001-identity-api/contracts/http-api.md), and what a token contains is in
[contracts/access-token.md](specs/001-identity-api/contracts/access-token.md).

## Prerequisites

- .NET SDK 10.0.100 or later in the 10.0 band (see `global.json`)
- Docker Desktop, running, for the integration tests
- `dotnet-ef` 10.0.4, to create the database or work with migrations:
  `dotnet tool install --global dotnet-ef --version 10.0.4`

## Build and test

From the repository root:

```powershell
dotnet build identity/identity.slnf
dotnet test identity/tests/Identity.UnitTests          # no Docker needed
dotnet test identity/tests/Identity.IntegrationTests   # Docker must be running
```

Run both before a pull request. The tests need no settings or secrets: they make their own keys and databases, and never touch
a hosted one.

## Run it locally

Settings go in `dotnet user-secrets`, never in a file. **This repository is public.**

1. **Get an empty PostgreSQL database that accepts encrypted connections**, because the API refuses to start without one. Use a
   database of your own, such as a personal Neon branch, or a local container:

   ```powershell
   docker run -d --name identity-db -p 127.0.0.1:5433:5432 -e POSTGRES_PASSWORD=<password> -e POSTGRES_DB=identity postgres:17 -c ssl=on -c ssl_cert_file=/etc/ssl/certs/ssl-cert-snakeoil.pem -c ssl_key_file=/etc/ssl/private/ssl-cert-snakeoil.key
   ```

   Its connection string is
   `Host=127.0.0.1;Port=5433;Database=identity;Username=postgres;Password=<password>;SSL Mode=Require`.

2. **Save the settings and create the tables:**

   ```powershell
   powershell -ExecutionPolicy Bypass -File identity/tools/New-SigningKey.ps1 -Local
   dotnet user-secrets set "ConnectionStrings:Default" "<connection string>" --project identity/Identity.Api
   dotnet user-secrets set "ConnectionStrings:Migrations" "<connection string>" --project identity/Identity.Api
   dotnet ef database update --project identity/Identity.Infrastructure --startup-project identity/Identity.Api
   ```

   The script makes a key pair without showing it. Identity gets both keys, and Conference gets the public one.

3. **Create the first account.** Set `BootstrapAdmin:FirstName`, `LastName`, `Email`, `Username` and `Password` in
   user-secrets, then run the command. Running it again changes nothing, so you can remove these settings afterwards.

   ```powershell
   dotnet run --project identity/Identity.Api -- first-hub-admin
   ```

4. **Start the API:**

   ```powershell
   dotnet run --project identity/Identity.Api --launch-profile http
   ```

   Swagger opens at `http://localhost:5175/swagger`, and [Identity.Api.http](Identity.Api/Identity.Api.http) has a request for
   every address.

When you request a password reset locally, the code appears in the API's console. Nowhere else: a hosted service can't deliver
codes yet, so there a request changes nothing.

## Settings

| Setting | Notes |
| --- | --- |
| `ConnectionStrings:Default` | Required. Must include `SSL Mode=Require` or stricter |
| `ConnectionStrings:Migrations` | Only for `dotnet ef database update`. On Neon, the direct (non-pooled) string |
| `Auth:SigningKey` | Required, **secret**. The private key, made by `New-SigningKey.ps1` |
| `HubToken:PublicKeys:0`, `:1` … | Required, not secret. Must include the public half of the private key |
| `HubToken:Issuer` | Required. `arbc-hub-dev` locally, already set. Each environment has its own, so they refuse each other's tokens |
| `Cors:AllowedOrigins` | Required outside Development: the hub's web addresses |
| `Auth:AccessTokenMinutes` and the other limits | Optional. The defaults are in [appsettings.json](Identity.Api/appsettings.json) |
| `BootstrapAdmin:*` | Only for `first-hub-admin`. For an account that exists already, `Username` is enough |

When a required setting is missing or wrong, the API doesn't start, and the message names the setting without showing its value.
More detail is in [contracts/configuration.md](specs/001-identity-api/contracts/configuration.md).

## Migrations

Migrations live in `Identity.Infrastructure/Persistence/Migrations` and never run at startup.

```powershell
dotnet ef migrations add <Name> --project identity/Identity.Infrastructure --startup-project identity/Identity.Api --output-dir Persistence/Migrations
```

CI fails when the model changed without a migration, and keeps the SQL for review as the `identity-migration-script` artifact.
Never rename or edit a migration that is already on `main`.

## Release

**Merging deploys nothing.** Only a tag does, even for a code-only change, whose migration step then applies nothing:

1. Merge to `main`, then review the `identity-migration-script` artifact of that commit's CI run.
2. Tag the commit and push the tag:

   ```powershell
   git tag identity-migrate-<date> <commit on main>
   git push origin identity-migrate-<date>
   ```

3. The *Identity migrate and deploy* workflow applies the migrations, deploys that exact commit, and waits until `/health`
   reports it in the `X-App-Commit` header.

This releases identity only. When a change needs both, release identity first: an app can't accept a token that identity doesn't
make yet.

### Settings on Render

Set these as environment variables (`__` marks nesting). Render sets `PORT` and `RENDER_GIT_COMMIT` itself.

| Variable | Value |
| --- | --- |
| `ConnectionStrings__Default` | `<string for identity_app>`, as `Initialize-IdentityDatabase.ps1` copies it. Never the string that runs migrations |
| `Auth__SigningKey` | `<private key>`. **Secret**, and for identity only |
| `HubToken__PublicKeys__0` | `<public key>`, the same one in identity and every app |
| `HubToken__Issuer` | `arbc-hub-test` on the testing services. Production gets `arbc-hub` |
| `Cors__AllowedOrigins__0` | `https://localhost:5173`, then the hub's web addresses as `__1`, `__2`. An `http://` address stops the API at startup |

When you change one, choose **Save and deploy**, which starts the running version again. *Save, rebuild, and deploy* makes a new
build, and a version is only released with a tag.

The workflow reads the GitHub environment `identity-hub`: secrets `NEON_DIRECT_DATABASE_URL` (database `identity`, direct string,
with the role that owns it) and `RENDER_DEPLOY_HOOK_URL`, and variable `API_URL`.

## Hosted setup

The owner does this once. Steps 6 and 7 of [quickstart.md](specs/001-identity-api/quickstart.md) have the details:

1. `Initialize-IdentityDatabase.ps1` creates the database `identity` and a limited login for each service, and copies a login's
   string for Render.
2. `New-SigningKey.ps1` makes the key pair and copies both keys for Render.
3. Create the Render service and the GitHub environment, with the settings above.
4. Release identity with its first tag, which creates the tables.
5. `Move-ConferenceAccounts.ps1` copies Conference's accounts.
6. `Add-FirstHubAdmin.ps1` makes the first hub admin.

The scripts are in [tools](tools), and each one starts with an explanation. Connection strings and keys go through the clipboard,
are never shown, and are cleared from it at the end. Never paste one into a chat, an issue or a screenshot.

Run one like this:

```powershell
powershell -ExecutionPolicy Bypass -File identity/tools/Move-ConferenceAccounts.ps1
```

### Moving Conference's accounts

Everyone keeps their ID, username and password, and their Conference access level becomes their role there. A Guest gets no role,
and nobody becomes a hub admin. Sessions, lockouts and reset codes aren't copied, so everyone signs in again once.

- It copies all accounts or none, and only reads Conference.
- Running it again adds only accounts that are missing. An account that identity already has is skipped, so a password or role
  that changed in Conference after the first run doesn't follow.
- At the end it compares both sides. The number that differ must be 0 after a first run.

For now it works on the testing copy only. The rules, and the order of steps for the real move, are in
[contracts/account-move.md](specs/001-identity-api/contracts/account-move.md).

### The first hub admin

`Add-FirstHubAdmin.ps1` asks for a username. An existing account gets the role and keeps its password; otherwise it asks for the
details of a new one. When there already is a hub admin, it changes nothing, and that person gives the role to others.

## Replace the signing key

**On a schedule**, without signing anyone out:

1. On Render, in identity and every app, copy the current `HubToken__PublicKeys__0` to a new variable `HubToken__PublicKeys__1`.
2. Run `New-SigningKey.ps1`. Paste the private key in identity as `Auth__SigningKey`, and **don't save yet**. Then paste the public
   key as `HubToken__PublicKeys__0` in identity and every app.
3. Save and deploy every app. When all of them run again, save and deploy identity. In the other order, the apps would refuse the
   new tokens for a while.
4. After 20 minutes, the last old token has run out. Delete `HubToken__PublicKeys__1` everywhere.

**After a leak**, skip steps 1 and 4, and save everything at once. Old access tokens stop working right away. Renewing doesn't
depend on this key, so people stay signed in.

Identity doesn't start when its private key doesn't belong to one of its public keys, so a mix-up shows immediately.

## After "Reset from parent"

Resetting the `conference-hub` branch in Neon also removes the database `identity`, with every account and role made there, and the
logins `identity_app` and `conference_app`. Identity doesn't work until you have done this:

1. Finish Conference's own steps first, in [its README](../apps/conference/README.md#refresh-the-copy-from-production). If the
   branch role's password changed, or you created the branch again, update `NEON_DIRECT_DATABASE_URL` in both GitHub environments.
2. Run `Initialize-IdentityDatabase.ps1`, and put the new string for `identity_app` on Render. When Conference already uses
   `conference_app`, run it once more for that one.
3. Release identity again with a new tag, which creates the tables.
4. Run `Move-ConferenceAccounts.ps1` and `Add-FirstHubAdmin.ps1`. Create accounts that existed only in identity by hand.

The signing key and the other settings stay as they are.
