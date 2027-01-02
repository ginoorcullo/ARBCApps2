# Conference Ask Us

Conference guests send questions to the speakers. Hosts and co-hosts sort them, queue them and show them on the
venue screen, and speakers upload and present their pages. This folder holds the back end; the React screens come
later in `web/src/apps/conference/`.

**Signing in is not here.** [Identity](../../identity/README.md) has the accounts, passwords and roles, and makes the access
tokens. Conference only checks them, and looks at the person's role in Conference. Guests need no account.

## Layout

```text
Conference.Domain/          entities and business rules
Conference.Application/     use cases (MediatR commands and queries, validators)
Conference.Infrastructure/  EF Core, migrations, R2 presentation storage, speaker names from identity
Conference.Api/             controllers, live-update hubs, startup; Dockerfile and Conference.Api.http
tests/
  Conference.UnitTests/         domain and application tests, no Docker
  Conference.IntegrationTests/  database, infrastructure and API tests, needs Docker
conference.slnf             solution filter: open this to work on Conference only
specs/                      feature specs, starting with 001-move-to-hub
```

Endpoints are under `/api/conference/`, live updates under `/hubs/conference/`, and the health check is `/health`.
The full list is in [specs/001-move-to-hub/contracts/http-api.md](specs/001-move-to-hub/contracts/http-api.md), except that
everything under `/api/conference/auth/` has moved to identity's `/api/identity/auth/`.

## Prerequisites

- .NET SDK 10.0.100 or later in the 10.0 band (see `global.json`)
- Docker Desktop, running, for the integration tests
- `dotnet-ef` 10.0.4, only to work with migrations: `dotnet tool install --global dotnet-ef --version 10.0.4`

## Build and test

From the repository root:

```powershell
dotnet build apps/conference/conference.slnf
dotnet test apps/conference/tests/Conference.UnitTests          # no Docker needed
dotnet test apps/conference/tests/Conference.IntegrationTests   # Docker must be running
```

`Conference.UnitTests` alone needs no Docker, so use it for quick feedback, and run both before a PR. The tests need
no settings or secrets: they start throwaway containers and never touch a hosted database.

## Run it locally

Settings go in `dotnet user-secrets`, never in a file. **This repository is public.**

1. **Set up identity first**, with the steps in [its README](../../identity/README.md#run-it-locally). Its key script also gives
   Conference the public key. Leave identity running: you need it to sign in and for the list of speakers. Everything else in
   Conference works without it.
2. **Give yourself a role in Conference**, for example `Admin`. The first hub admin has none. Use "give a role" in
   [Identity.Api.http](../../identity/Identity.Api/Identity.Api.http), then sign in again, because the role is in the token.
3. **Save Conference's own setting, create its tables and start it.** Use another database than identity's:

   ```powershell
   dotnet user-secrets set "ConnectionStrings:Default" "<local connection string>" --project apps/conference/Conference.Api
   dotnet ef database update --project apps/conference/Conference.Infrastructure --startup-project apps/conference/Conference.Api
   dotnet run --project apps/conference/Conference.Api --launch-profile http
   ```

Swagger then opens at `http://localhost:5174/swagger`, and `Conference.Api/Conference.Api.http` has a request for
every endpoint. Both need an access token from identity.

| Setting | Notes |
| --- | --- |
| `ConnectionStrings:Default` | A PostgreSQL database of your own, such as a personal Neon branch. It must include `SSL Mode=Require`. Never production |
| `HubToken:PublicKeys:0` | Identity's public key. `New-SigningKey.ps1 -Local` sets it. Not a secret |
| `HubToken:Issuer`, `Identity:BaseUrl` | Already set for local use, in `appsettings.Development.json` |
| `ConnectionStrings:Migrations` | Optional: your database's direct (non-pooled) string, used only by `dotnet ef database update` |
| `PresentationStorage:*` | Optional in Development: unset keeps presentations in memory |

Startup stops with a clear message when a required setting is missing or invalid.

> The project kept its `UserSecretsId` from the old repository, so secrets you set there apply here too. Check that
> neither connection string points at production before you run the API or `dotnet ef database update`.

## Migrations

Migrations live in `Conference.Infrastructure/Persistence/Migrations` and never run at startup.

```powershell
dotnet ef migrations add <Name> --project apps/conference/Conference.Infrastructure --startup-project apps/conference/Conference.Api --output-dir Persistence/Migrations
```

CI fails when the model changed without a migration, and keeps the SQL for review as the `migration-script` artifact.
Never rename or edit a migration that is already on `main`: production has recorded its name.

## Deploy

The hub's Conference API is its own Render service. It runs **next to the old one** until cutover, on a copy of the
production data (Neon branch `conference-hub`) with its own R2 bucket (`conference-hub`). Real users stay on the old
service. Production credentials are never stored in the hub: not in a file, a GitHub secret or a Render setting.

**Merging deploys nothing.** Only a tag does, even for a code-only change, whose migration step then applies nothing:

1. Merge to `main`, then review the `migration-script` artifact of that commit's CI run.
2. Tag the commit and push the tag:

   ```powershell
   git tag conference-migrate-<date> <commit on main>
   git push origin conference-migrate-<date>
   ```

3. The *Conference migrate and deploy* workflow applies the migrations, deploys that exact commit, and waits until
   `/health` reports it in the `X-App-Commit` header.

### Settings

Set these as environment variables on Render (`__` marks nesting). Details are in
[specs/001-move-to-hub/contracts/configuration.md](specs/001-move-to-hub/contracts/configuration.md).

| Variable | Value |
| --- | --- |
| `ConnectionStrings__Default` | `<string for conference_app>`, as [Initialize-IdentityDatabase.ps1](../../identity/tools/Initialize-IdentityDatabase.ps1) copies it. Never the string that runs migrations |
| `HubToken__Issuer` | `arbc-hub-test`, the same as identity's |
| `HubToken__PublicKeys__0` | `<public key>`, the same as identity's. Not a secret |
| `Identity__BaseUrl` | `<identity's https address>` |
| `Cors__AllowedOrigins__0` | `https://localhost:5173`, then the hub's web addresses as `__1`, `__2`. An `http://` address stops the API at startup outside Development |
| `PresentationStorage__AccountId` | `<Cloudflare account ID>`: only the 32 characters, not the bucket's web address |
| `PresentationStorage__Bucket` | `conference-hub` |
| `PresentationStorage__AccessKeyId`, `PresentationStorage__SecretAccessKey` | `<R2 token limited to that bucket>` |

> **The first release with the hub's sign-in** has its own order: add the new variables, release, check every role, and only then
> change the connection string and delete `Auth__SigningKey`. Follow step 8 of
> [identity's quickstart](../../identity/specs/001-identity-api/quickstart.md).

The workflow reads the GitHub environment `conference-hub`: secrets `NEON_DIRECT_DATABASE_URL` and
`RENDER_DEPLOY_HOOK_URL`, and variable `API_URL`.

### One-time hosted setup

The owner follows step 6 of [specs/001-move-to-hub/quickstart.md](specs/001-move-to-hub/quickstart.md) once: Neon
branch, clean-up, R2 bucket, Render service, GitHub environment.

### Refresh the copy from production

The copy gets no new production data by itself. To refresh it:

1. Suspend the Render service.
2. In Neon, use "Reset from parent" on the `conference-hub` branch. If you create the branch again instead, turn its
   auto-delete (expiration) off, or Neon removes it and the service loses its database. Both ways also remove identity's
   database. [Identity's README](../../identity/README.md#after-reset-from-parent) has the steps to bring it back.
3. Reset the role's password on the branch again if needed, and repeat the check that production refuses the branch's
   credentials (quickstart step 6.1). Update the connection strings on Render and GitHub if the password changed.
4. With the **branch** selected, run the clean-up SQL in
   [specs/001-move-to-hub/data-model.md](specs/001-move-to-hub/data-model.md). It blanks guests' names and churches, and
   deletes copied sessions and reset codes.
5. Resume the Render service.
6. Bring identity back. Its accounts are copied again from the account tables in this copy (`users.*` and `reference.Access`).
   Conference itself no longer uses those tables, but they must stay for that.

[tools/Initialize-NeonBranch.ps1](tools/Initialize-NeonBranch.ps1) does the checks and the clean-up in steps 3 and 4,
then copies the two connection strings for you to paste. It stops before changing anything if a string belongs to the
wrong branch. Reset the password first. It needs Docker.

Its string for Render signs in with the branch's own role. Once Conference uses `conference_app`, don't paste that one: take the
string that identity's `Initialize-IdentityDatabase.ps1` copies for `conference_app`.

```powershell
powershell -ExecutionPolicy Bypass -File apps/conference/tools/Initialize-NeonBranch.ps1
```

### Check every role after a release

[tools/Test-Walkthrough.ps1](tools/Test-Walkthrough.ps1) plays every role against the hosted services, and ends with
`RESULT: <n> OK, 0 failed`. Sign in as a hub admin who is also Admin in Conference:

```powershell
powershell -ExecutionPolicy Bypass -File apps/conference/tools/Test-Walkthrough.ps1 -Api <Conference's address> -Identity <identity's address>
```

Add `-CheckShutOut` to also check that someone whose account is turned off is locked out. That takes about 16 minutes more,
because an access token works until it runs out.

**Only run it on the testing services, never on ones that real users use:** each run leaves five "Walkthrough" accounts behind,
turned off, and six test questions, and briefly switches the display.

## Where this came from

- **Source:** the old ARBCApps repository, branch `conf-askusdotnet2026`, commit `00cd52c`.
- **Earlier features:** specs 001–019 stay in that repository's `specs/` folder, which is read-only for this purpose.
  Code comments that mention "feature 0NN", or a path such as `documentation/r2-setup.md` or
  `ai-context/pending-todo.md`, refer to files there. The hub's own numbering starts again at 001.
- **Until cutover:** the old repository takes urgent fixes only, and each fix is copied here within one week. A fix to code
  that has moved to `shared/` goes there instead ([shared/README.md](../../shared/README.md) lists what moved).
