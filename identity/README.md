# Identity

The hub's sign-in. Each person has one account with a role per app, and this is the only service that knows passwords and
makes access tokens. It signs them with a private key (RS256). Every app only checks them, with the public key, through
`AddHubAuthentication` from `shared/`.

**What works today:** signing in with email or username, sessions of up to 7 days with renewals that work once, lockout after
five wrong passwords, seeing your own profile and roles, changing a password, resetting it with a one-time code, and creating
the first hub admin. A hub admin can create accounts, give, change and take away roles, turn an account off and on, and hand
over a reset code. There is always at least one hub admin left. Still to come in step 4: moving Conference's accounts, and
hosting. Until then, Conference still signs its own users in.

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
