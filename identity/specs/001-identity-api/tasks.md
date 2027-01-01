# Tasks: One sign-in for the whole hub

**Input**: Design documents from `identity/specs/001-identity-api/`

**Prerequisites**: [plan.md](plan.md), [spec.md](spec.md), [research.md](research.md), [data-model.md](data-model.md),
[contracts/](contracts/), [quickstart.md](quickstart.md)

**Tests**: included, because the constitution requires them for every handler, validator, domain rule and endpoint.

**Organization**: by pull request, in the order of plan.md, and by user story inside each one. Story 2 has priority 1 but comes
late: Conference can only switch over when identity is running.

| Pull request | Phases | Stories |
| --- | --- | --- |
| 1 `shared/hub-tokens` | 1, 2 | Base for all |
| 2 `identity/sign-in` | 3, 4, 5 | US1, US5, US6 |
| 3 `identity/accounts` | 6, 7, 8 | US3, US4, US6 |
| Owner: hosting and account move | 9 | US4, US6 |
| 4 `conference/hub-sign-in` | 10 | US2 |
| Owner: release Conference | 11 | US2, US6 |
| 5 `docs/step-4-done` | 12 | |

## Format: `[ID] [P?] [Story] Description`

- **[P]**: can run in parallel (different files, no dependency on an unfinished task)
- **[Story]**: US1 to US6 from the spec
- **OWNER**: only the repository owner can do it, or it needs the owner's go-ahead at that moment
- `CONF` = `apps/conference`, with tests `CONF-UT` = `CONF/tests/Conference.UnitTests` and `CONF-IT` =
  `CONF/tests/Conference.IntegrationTests`
- `ID` = `identity`, with tests `ID-UT` = `ID/tests/Identity.UnitTests` and `ID-IT` = `ID/tests/Identity.IntegrationTests`
- `ST` = `shared/tests/Shared.UnitTests`

**Baseline** (measured 2027-01-01 at `2bb3c5e`, and the same at `7780943`): 0 build warnings; 80 tests in `ST`, 405 in
`CONF-UT`, 596 in `CONF-IT` (one of them is skipped). Of the 405, 150 are about sign-in (114 in `Application/Auth`, 36 in
`Domain/Users`).

**Rules for every task**

- Each pull request starts from an up-to-date `main`, on the branch in the table. Branches, commits, pushes, pull requests and
  tags need the owner's go-ahead.
- No real secret in any file, test, log or chat. Tests create their keys while they run.
- No new package. Copied projects keep Conference's package versions (research R17).
- **Copied code**: "copy" means from Conference, with the namespace changed. Rewrite comments that cite old numbers ("FR-013",
  "feature 007, research R6") so they explain themselves. Conference's original stays until Phase 10.
- **Copied tests** keep their assertions, except where a task names the change.
- Public types and members get XML documentation, and `var` isn't used (`ai-context/coding-standards.md`).

---

## Phase 1: Setup

- [X] T001 Confirm the baseline above on the branch `shared/hub-tokens`: build `ARBCApps2.sln` and run the three test projects. If `main` has moved past `2bb3c5e`, write the new numbers into the baseline in `identity/specs/001-identity-api/tasks.md`

---

## Phase 2: Foundational (blocks every story) — pull request 1

**Purpose**: the shared token check, two pieces identity needs from Conference, and one detection script for all CI workflows.
Conference behaves as before.

- [X] T002 [P] Create `shared/Shared.Domain/HubClaims.cs`: constants for `sub`, `sid`, `unique_name`, `name` and `jti`, the audience `arbc-hub`, and `RoleFor(string appCode)`, which returns `role.<app>` (FR-025, [contracts/access-token.md](contracts/access-token.md)). Test the exact values in `ST/Domain/HubClaimsTests.cs`, because every app reads them
- [X] T003 [P] Create `shared/Shared.Infrastructure/DatabaseRetryExtensions.cs` with `EnableNeonRetry()` for `NpgsqlDbContextOptionsBuilder`, using the values from `CONF/Conference.Infrastructure/DependencyInjection.cs` (5 retries, at most 10 seconds apart). In `ST/Infrastructure/DatabaseRetryExtensionsTests.cs`, check that a context built with it uses a retrying execution strategy; no database needed
- [X] T004 [P] Create `shared/Shared.Api/HealthEndpoint.cs` with `MapHealthWithCommit(this WebApplication app)`: the `/health` mapping from `CONF/Conference.Api/Program.cs`, anonymous, with the `X-App-Commit` header from `RENDER_GIT_COMMIT` and the text body
- [X] T005 Add to `shared/Shared.Api/Shared.Api.csproj` the packages `Microsoft.AspNetCore.Authentication.JwtBearer` 10.0.15 and the pinned `Microsoft.Bcl.Cryptography` 10.0.16, with the comment it has in `CONF/Conference.Infrastructure/Conference.Infrastructure.csproj`. Both are already used in the hub. Expect 0 warnings
- [X] T006 Create `shared/Shared.Api/HubTokenOptions.cs` (`Issuer`, `PublicKeys`, section `HubToken`) and `HubTokenOptionsValidator.cs`. Refuse a blank issuer, an empty list, an entry that isn't an RSA public key of at least 2048 bits, and an entry that is a private key. Each message names the setting, for example `HubToken:PublicKeys:1`, and never shows the value ([contracts/configuration.md](contracts/configuration.md), FR-044)
- [X] T007 Create `shared/Shared.Api/HubAuthentication.cs` with `AddHubAuthentication(this IServiceCollection, IConfiguration, string appCode)`: binds and checks the options at startup, then sets up JWT bearer with RS256 only, the issuer, the audience, all listed keys with their thumbprint as `kid`, 30 seconds of tolerance, `MapInboundClaims = false`, name claim `unique_name` and role claim `HubClaims.RoleFor(appCode)` (FR-024 to FR-027, research R1 to R3). It never contacts another service
- [X] T008 [P] Create `ST/Api/HubTokenOptionsValidatorTests.cs`: one test per refusal in T006, several bad entries reported together, and no message that contains the value
- [X] T009 [P] Create `ST/Api/HubAuthenticationTests.cs`, which checks tokens with the registered `JwtBearerOptions` and needs no web server. Accepted: a good token, and tokens of both keys while two are trusted (FR-029). Refused: a removed key, a foreign key, another issuer (FR-028), another audience, expired by more than 30 seconds, a payload changed to `Admin`, `alg: none`, and HS256 signed with the public key as its secret (SC-004). Host in `conference` and Admin in another app is only Host in `conference`. A token without `role.conference` has no role there
- [X] T010 Use `EnableNeonRetry()` in `CONF/Conference.Infrastructure/DependencyInjection.cs` and `MapHealthWithCommit()` in `CONF/Conference.Api/Program.cs`, replacing the lines they came from. Nothing else in Conference changes
- [X] T011 [P] Create `.github/scripts/detect-changes.sh <output> <pattern>...` from the "Compare changed files" step in `.github/workflows/conference-ci.yml`: same environment variables, three-dot comparison for pull requests, `--no-renames`, and "changed" when there is no usable base commit. Create `.github/scripts/detect-changes.tests.sh`, which makes a throwaway git repository and covers: a match, no match, a file moved out of the area, a missing base commit, a push, and newer commits on `main` that don't count
- [X] T012 In `.github/workflows/conference-ci.yml` and `shared-ci.yml`, replace that step's script with a call to `detect-changes.sh` and the same patterns, quoted. Add a step to `Shared – build and test` that runs `detect-changes.tests.sh`. Job names don't change ([contracts/workflows.md](contracts/workflows.md))
- [X] T013 [P] Update the documents: `shared/README.md` (new pieces, the `HubToken` settings, and the line that says JWT comes later), `ai-context/coding-standards.md` (Authentication: `AddHubAuthentication`, one role claim per app), `.github/workflows/README.md` (the detection script)
- [X] T014 Prove that the tests of `HubTokenOptionsValidator.cs`, `HubAuthentication.cs` and `detect-changes.sh` can fail: break each guarded line, see a test fail, restore it. Run everything: `CONF-UT` 405 and `CONF-IT` 596 as before, `ST` more than 80, 0 warnings, and build the Conference image. Commit in three parts: token check, moved pieces, CI script
- [X] T015 OWNER: approve the push and pull request 1. Expect all `Shared –` and `Conference –` jobs to run, because `shared/` changed. Merge

**Checkpoint**: any API can check hub tokens with one call. Nobody issues them yet

---

## Phase 3: User Story 1 - Sign in once for the hub (Priority: P1) 🎯 MVP — pull request 2

**Goal**: an account signs in, stays signed in for up to 7 days, sees its roles, and signs out.

**Independent Test**: with one account: sign in, `/me`, renew, sign out, and see the renewal refused.

### Projects

- [X] T016 [US1] Create `ID/Identity.Domain`, `ID/Identity.Application`, `ID/Identity.Infrastructure` and `ID/Identity.Api`, each with its `.csproj`, modelled on Conference's: same properties, versions and shared references. Infrastructure has no `AWSSDK.S3` and keeps the `Microsoft.Bcl.Cryptography` pin. Api gets JWT bearer through `Shared.Api`, and a new `UserSecretsId`
- [X] T017 [US1] Create `ID-UT/Identity.UnitTests.csproj` and `ID-IT/Identity.IntegrationTests.csproj`, modelled on Conference's two test projects, without the SignalR client
- [X] T018 [US1] Add the six projects to `ARBCApps2.sln` (folders `identity` and `identity/tests`) and create `ID/identity.slnf` (path `..\\ARBCApps2.sln`) with them and the four shared libraries. Build it

### Domain

- [X] T019 [P] [US1] Create `ID/Identity.Domain/Apps/App.cs` (`Code`: key, varchar(30), "Lowercase letters, digits and `-`"; `Name`: varchar(50); `Version`: int, with a method that raises it) and `AppRole.cs` (key `AppCode` + `Name`, varchar(30) each; `DisplayName` varchar(50)). Add constants for the code `hub` and its role `Admin` (research R4, R5)
- [X] T020 [US1] Create `User.cs`, `UserDetails.cs`, `UserAppRole.cs`, `UserErrors.cs` and `AuthErrors.cs` in `ID/Identity.Domain/Accounts/`, copied without the access level. Limits as in [data-model.md](data-model.md): names and username 1 to 50 characters, email 1 to 254 with `@`, all trimmed. New: `IsActive` (`true` for new accounts), `Roles`, `GiveRole(AppRole)` (a second role in the same app replaces the first, FR-002), `RoleIn(appCode)`, and `CanSignIn(now)` (turned on and not locked). `AuthErrors` leaves out `AccessLevelNotAllowed`
- [X] T021 [P] [US1] Copy `RefreshToken.cs`, `PasswordResetCode.cs` and `PasswordRules.cs` (8 to 128 characters, FR-014) to `ID/Identity.Domain/Accounts/`. `PasswordResetCode.Issue` gets `requestedByAdmin` (FR-018)
- [X] T022 [US1] Copy the four files of `CONF-UT/Domain/Users/` to `ID-UT/Domain/Accounts/`. Add tests for `GiveRole`, `RoleIn`, `CanSignIn` and `App`

### Application

- [X] T023 [US1] Create `ID/Identity.Application/Abstractions/`: copy the sign-in interfaces and `AuthOptions`. `ICurrentUser` gets `RoleIn(appCode)` instead of `AccessLevel`. `AuthOptions` loses `Audience` (now in `HubClaims`); its `Issuer` is filled from `HubToken:Issuer` in T030. `IRefreshTokenRepository` gets `RemoveExpiredAsync(now)`. `IAppRepository` reads an app with its roles. `IAccountQueries` replaces `IUserQueries`
- [X] T024 [US1] Copy `Login`, `Refresh`, `Logout` and `GetCurrentUser`, `SessionTokenFactory.cs`, `AuthTokens.cs` and `AccountRules.cs` to `ID/Identity.Application/Auth/`, with `DependencyInjection.cs`. Sign-in by email or username, the lockout, the 15 minutes, the 7 days and the single use of a renewal stay as they are (FR-007, FR-009 to FR-011). Changes: a turned-off account gets the same answer in about the same time as a locked one, and its failed attempts aren't counted (FR-008); renewing refuses a turned-off account, while a lockout still doesn't block renewing, as today; a successful sign-in calls `RemoveExpiredAsync` after saving (research R11); the profile has `roles` by app instead of `accessLevel` (FR-013)
- [X] T025 [US1] Copy the matching tests and fakes from `CONF-UT/Application/Auth/` and `CONF-UT/Application/Fakes/` to `ID-UT/Application/`. Add tests for each change in T024, and that renewing reads the roles again, so a changed role is in the next token (FR-021)

### Infrastructure

- [X] T026 [US1] Create `IdentityDbContext.cs` and the entity configurations in `ID/Identity.Infrastructure/Persistence/`, all tables in schema `identity`, following [data-model.md](data-model.md): the case-insensitive collation for email and username (FR-001), key `UserId` + `AppCode` and the two-column reference to `AppRole` (FR-005), `App.Version` as concurrency token, an index on `RefreshToken.ExpiresAt`, `ConfigureAudit()` on every table (FR-042), and the seed rows for `hub` and `conference`
- [X] T027 [US1] Create the repositories, `AccountQueries.cs` and `UnitOfWork.cs` in the same folder, copied and adapted. `UnitOfWork` maps the unique email and username indexes to `Auth.EmailInUse` and `Auth.UsernameTaken`, and a refresh token used twice to `Auth.InvalidRefreshToken`. `RemoveExpiredAsync` deletes only rows whose `ExpiresAt` has passed, logs its own failure and never throws (FR-040)
- [X] T028 [P] [US1] Create in `ID/Identity.Infrastructure/Security/`: `RsaAccessTokenIssuer.cs` (RS256, `kid` from the thumbprint, exactly the claims in [contracts/access-token.md](contracts/access-token.md), names from `HubClaims`), and copies of `AspNetPasswordHasher.cs`, `Sha256SecretGenerator.cs` and `LoggerSecurityEventLog.cs`. The log gets one new event, "role given", which T034 needs
- [X] T029 [US1] Create `ID/Identity.Infrastructure/DependencyInjection.cs` with `AddDatabaseOptions`, `EnableNeonRetry` and the audit step, and `ID/Identity.Api/DesignTimeDbContextFactory.cs`. Generate the migration `InitialCreate` in `Persistence/Migrations`, and read it: only schema `identity`, the collation and the seed rows

### API

- [X] T030 [US1] Create `ID/Identity.Api/Program.cs` with the order of Conference's: port, proxy headers first, Swagger in Development only, CORS before the HTTPS redirect (`GET`, `POST`, `PUT`, `DELETE`; FR-045), `AddHubAuthentication(configuration, "hub")`, the policy `HubAdminOnly`, `MapHealthWithCommit`. No migration at startup (FR-043). Add `Authentication/AuthOptionsValidator.cs`: Conference's ranges, and `Auth:SigningKey` must be a Base64 PKCS#8 RSA private key of at least 2048 bits whose public half is in `HubToken:PublicKeys` (FR-044)
- [X] T031 [US1] Create `Controllers/AuthController.cs` in `ID/Identity.Api/` (`[Route("api/identity/[controller]")]`) with `login`, `refresh-token`, `logout` and `me`, plus `Contracts/Auth/` and `Services/HttpContextCurrentUser.cs`, as in [contracts/http-api.md](contracts/http-api.md). Only the first three have `[AllowAnonymous]`; signing out works after the access token has run out (FR-012)
- [X] T032 [P] [US1] Create `ID/Identity.Api/appsettings.json` (empty values for secrets), `appsettings.Development.json` (`HubToken:Issuer` `arbc-hub-dev`, CORS `http://localhost:5173`), `Properties/launchSettings.json` (`http://localhost:5175`, `https://localhost:7071`) and `Identity.Api.http`
- [X] T033 [US1] Create the command `new-signing-key` in `ID/Identity.Api/Commands/`. It runs before any setting is read, prints the key pair, and refuses when the output is a visible terminal. Create `ID/tools/New-SigningKey.ps1`, which uses it: with `-Local` it puts the pair in the user-secrets of `Identity.Api` and `Conference.Api` through standard input; without it, it copies first the private and then the public key to the clipboard and clears it at the end. It never shows the private key

### The first account

- [X] T034 [US3] Create `CreateFirstHubAdmin` in `ID/Identity.Application/Setup/` and the command `first-hub-admin` in `ID/Identity.Api/Commands/` (US3-7, FR-023, research R13). A hub admin exists: change nothing. The username belongs to an account: give it the role and keep its password; refuse if the account is off. Otherwise create the account, and name the missing `BootstrapAdmin` settings if any. It is here because nobody can sign in without an account. Create `ID/Identity.Domain/Accounts/AccountErrors.cs` with the one code it needs, `Accounts.TurnedOff`. Unit tests for each case in `ID-UT/Application/Setup/`

### Integration tests and check

- [X] T035 [P] [US1] Create `ID-IT/Database/`: `PostgresFixture.cs`, `DatabaseTestBase.cs`, and the copied persistence, unit-of-work, migration and audit tests. Add: a second role in one app replaces the first; `Host` in app `hub` is refused by the database; the seed rows are exactly those in data-model.md; `RemoveExpiredAsync` deletes an expired token and keeps a used one that hasn't expired (FR-040, SC-008)
- [X] T036 [P] [US1] Create `ID-IT/Infrastructure/` and `ID-IT/SetUpFixtureScopeTests.cs`: the copied hasher, secret generator and registration tests, and `RsaAccessTokenIssuerTests.cs`: a token from the real issuer passes the real `AddHubAuthentication` check, has one claim per role, and has none for an app without a role
- [X] T037 [US1] Create `ID-IT/Api/`: `ApiFactory.cs` with a key pair made at run time, and the copied tests for sign-in, renewal, sign-out, `/me`, CORS, controller layout, Swagger, health, the design-time factory and the current user. Add `StartupConfigurationTests.cs`: each bad setting stops the start, is named and never shown, including a private key that doesn't match the public list. Add: two renewals at the same moment give one success
- [X] T038 [US1] Run `ID/identity.slnf`'s tests, and check for pending model changes. Commit in parts: projects and domain, use cases, database, API

**Checkpoint**: Story 1 works against a local database

---

## Phase 4: User Story 5 - Change or recover a password (Priority: P3) — pull request 2

**Goal**: people change their password, or set a new one with a code. Codes made by a hub admin come in Phase 6.

**Independent Test**: change a password and see other sessions end. In Development, request a code, read it in the console log,
use it, and see it refused the second time.

- [X] T039 [US5] Copy `ChangePassword`, `ForgotPassword` and `ResetPassword` to `ID/Identity.Application/Auth/` (FR-015, FR-016). Changes: `IPasswordResetSender` gets `CanDeliver`, and when it is false, a request changes nothing in the database and still answers 202; the hourly limit counts only codes with `RequestedByAdmin` false (FR-018); a turned-off account can't change its password, request a code or use one
- [X] T040 [P] [US5] Copy the two senders to `ID/Identity.Infrastructure/Security/`. `LoggingPasswordResetSender` can deliver and is registered in Development only. `NullPasswordResetSender` can't, and is registered everywhere else
- [X] T041 [US5] Add `change-password`, `forgot-password` and `reset-password` to `ID/Identity.Api/Controllers/AuthController.cs`, with their contracts and requests in `Identity.Api.http`
- [X] T042 [US5] Copy the matching tests from `CONF-UT` and `CONF-IT` to `ID-UT/Application/Auth/` and `ID-IT/Api/`. Add: outside Development a request leaves an existing code usable and logs no code (US5-8); in Development the code is in the log (US5-7); codes by a hub admin don't count toward the limit. Commit

**Checkpoint**: everything Conference's sign-in could do works in identity, except creating accounts

---

## Phase 5: User Story 6 - Identity is checked like the other services (Priority: P3) — pull request 2

**Goal**: identity has its own image and its own automatic checks.

**Independent Test**: the pull request runs the four `Identity –` jobs.

- [X] T043 [P] [US6] Create `ID/Identity.Api/Dockerfile`, modelled on Conference's: build from the repository root, chiseled image, non-root user, no `ARG`. Add identity's four source folders to `.dockerignore` by name, and exclude its Dockerfile
- [X] T044 [US6] Create `.github/workflows/identity-ci.yml` as [contracts/workflows.md](contracts/workflows.md) says: the four jobs, `detect-changes.sh` with the listed paths, no secrets, artifacts `identity-test-results` and `identity-migration-script`. The container job makes a throwaway key pair with `openssl`, waits for `/health`, and expects 404 on `/swagger/index.html`. Try the path lists of all three CI workflows: a file in `identity/` runs only Identity's jobs, a file in `shared/` runs all three, and `documentation/todo.md` runs none (US6-1, US6-2)
- [X] T045 [US6] Build the image from `ID/Identity.Api/Dockerfile` and run the container job's checks locally. Remove the container afterwards
- [X] T046 [P] [US6] Update `ID/README.md` (layout, prerequisites, tests, running locally, settings with placeholders), `.github/workflows/README.md`, `README.md` and `CLAUDE.md` (identity has code; `ID/identity.slnf`)
- [X] T047 [US1] Follow quickstart steps 1 to 3 as far as they exist, with an empty database of your own: keys, migration, first hub admin twice, sign-in, `/me`, renewal, reuse of an old renewal, console code. Compare the names of the copied tests with Conference's. Check the diff for secrets
- [ ] T048 [US6] In `documentation/todo.md`, tick "Sign tokens with a private key" and "Clean up expired refresh tokens". OWNER: approve the push and pull request 2. Expect the `Identity –` jobs to pass within 15 minutes. Merge
- [ ] T049 [US6] OWNER: add `Identity – detect changes`, `Identity – build and test` and `Identity – API container` to the required checks in the "Protect main" ruleset, now that `identity-ci.yml` is on `main`

**Checkpoint**: the MVP is on `main`: identity signs people in, tested by CI. Nothing is hosted

---

## Phase 6: User Story 3 - Hub admins manage accounts and roles (Priority: P2) — pull request 3

**Goal**: a hub admin creates accounts, gives, changes and removes roles, turns accounts off and on, and creates reset codes.

**Independent Test**: as a hub admin, do each of these and check its effect. As a Conference Admin, see each one refused with
403.

- [ ] T050 [P] [US3] Add to `ID/Identity.Domain/Accounts/`: the other four `Accounts.*` codes from [contracts/http-api.md](contracts/http-api.md) in `AccountErrors.cs`; `User.RemoveRole`, `TurnOff` and `TurnOn` (roles are kept); and `HubAdminRule.cs`: the last hub admin whose account is on can't lose the role or be turned off (FR-022). Tests in `ID-UT/Domain/Accounts/`
- [ ] T051 [US3] Create `CreateAccount` in `ID/Identity.Application/Accounts/` from Conference's `Signup`, with a `roles` map instead of the access level. Unknown apps or roles give `Accounts.UnknownRole`. No roles at all is allowed. A taken email or username says which one (US3-2)
- [ ] T052 [US3] Create `GiveRole` and `RemoveRole` in `ID/Identity.Application/Accounts/`. Giving a role in an app replaces the earlier one. Removing a role that isn't there succeeds. Taking away `hub` `Admin` applies `HubAdminRule` and raises `App.Version` of `hub`, so two hub admins can't remove each other at the same moment (research R4)
- [ ] T053 [US3] Create `SetAccountActive` in `ID/Identity.Application/Accounts/`. Turning off applies the same rule and version, ends every session and cancels unused codes. Turning on brings back the same roles. Repeating either one changes nothing
- [ ] T054 [US5] Create `CreateResetCode` in `ID/Identity.Application/Accounts/`: cancels older codes, stores only the hash, returns the code once with its end time (FR-017, US5-6), and refuses an account that is off with `Accounts.TurnedOff`
- [ ] T055 [P] [US3] Create `ListAccounts` in `ID/Identity.Application/Accounts/` and `ListApps` in `ID/Identity.Application/Apps/`. Accounts are sorted by last then first name, and the query never reads `UserDetails`
- [ ] T056 [P] [US2] Create `ListPeople` in `ID/Identity.Application/People/` (FR-032): only for callers with a role in that app, otherwise 403. IDs and names only, without accounts that are off. `role` is required, and an unknown one gives `Accounts.UnknownRole`
- [ ] T057 [US3] Add to `ISecurityEventLog` and `ID/Identity.Infrastructure/Security/LoggerSecurityEventLog.cs`: account turned off, turned on, role changed, role removed, reset code created by a hub admin. Each has the account's ID and who did it, never a code (FR-041, research R18)
- [ ] T058 [US3] Extend `ID/Identity.Infrastructure/Persistence/UnitOfWork.cs`: a conflict on `App`, or on the same person's role, gives `Accounts.ChangedByOthers`
- [ ] T059 [US3] Create `AccountsController.cs` and `AppsController.cs` in `ID/Identity.Api/Controllers/` with their contracts, as in [contracts/http-api.md](contracts/http-api.md). `HubAdminOnly` on everything except `people` (FR-019, FR-020). The reset code is sent with `Cache-Control: no-store`. Add the requests to `Identity.Api.http`
- [ ] T060 [P] [US3] Unit tests in `ID-UT/Application/Accounts/`, `Apps/` and `People/` for every handler and validator of T051 to T056, including the security events
- [ ] T061 [US3] Integration tests in `ID-IT/Api/` for every address: 401, 403 for a Conference Admin who isn't a hub admin (FR-019), and each error code. Then the effects: a new account signs in with exactly its roles; a role change is in the next renewal (US3-3); a turned-off account can't sign in or renew, and has the same roles after turning on (US3-4). No answer or log contains a password hash or code, apart from the one answer that returns the code
- [ ] T062 [US3] In `ID-IT/Database/HubAdminConcurrencyTests.cs`: two hub admins who remove each other at the same moment leave exactly one. Prove that the tests for `HubAdminRule`, the version and the 403 can fail. Commit

**Checkpoint**: FR-019 to FR-022 work locally, and nobody needs the database to manage people (SC-009)

---

## Phase 7: User Story 4 - Existing accounts carry over (Priority: P2) — pull request 3

**Goal**: a script the owner runs copies Conference's accounts once, all or nothing.

**Independent Test**: the script against two local containers with one account per access level: 5 added, then 0 added and 5
skipped.

- [ ] T063 [P] [US4] Create `ID/tools/export-conference-accounts.sql` (reads the columns in [contracts/account-move.md](contracts/account-move.md), named one by one, ordered by ID) and `ID/tools/move-conference-accounts.sql` for `psql`, in one transaction. The second one stops without changing anything when: the number of rows that arrived isn't the number counted before (a broken pipe must not move half of the accounts); an account to add has an email or username of another ID; an access level isn't 1 to 5. It names IDs and reasons only. Otherwise it adds the missing accounts with their old audit values, and prints `read`, `added` and `skipped` (FR-034 to FR-036)
- [ ] T064 [US4] Create `ID-IT/Database/MoveConferenceAccountsTests.cs`, which runs both files with `psql` inside the test container, between two databases: identity's from its migrations, and Conference's four needed tables from a small SQL file in the test project. Cases: all five access levels; ID, names, email, username, hash and audit values unchanged; Guest gets no role; nobody becomes a hub admin; no session, code, failed attempt or lockout arrives (US4-3); a second run adds 0; a changed account is skipped and not overwritten; a used username cancels everything; the same conflict on a skipped account doesn't; an unknown level cancels everything; a wrong count cancels everything; the output contains no hash. A moved account signs in with its old password (US4-2)
- [ ] T065 [US4] Create `ID/tools/Move-ConferenceAccounts.ps1` in the style of `CONF/tools/Initialize-NeonBranch.ps1`: both strings from the clipboard, all checks in the contract (direct strings, right tables, the `conference-hub` compute ID for both), counts on both sides, `MOVE` to go on, and both `psql` in one container. Then it compares both sides by a checksum per account and reports how many differ, with their IDs. Nothing secret is printed or written to disk, and the clipboard is cleared, also after an error (FR-037, FR-038)
- [ ] T066 [P] [US4] Create `ID/tools/Add-FirstHubAdmin.ps1`: asks for the connection string (clipboard) and the username, and only for a new account also for names, email and a hidden password. It runs `first-hub-admin` through environment variables that exist only while it runs
- [ ] T067 [P] [US4] Create `ID/tools/limited-roles.sql` and `ID/tools/Initialize-IdentityDatabase.ps1` (research R6, quickstart 6.1 and 6.2). Safe to run again. It checks the compute ID and that the login owns Conference's database, or stops. It creates the database and schema `identity` and the two roles with random temporary passwords, and allows only listed roles to connect to each database. `identity_app`: read and write rows in schema `identity`, also in tables that later migrations add. `conference_app`: read and write rows in schema `question` including later tables, and read `reference."QuestionStatus"`. It proves that each role is refused by the other database. After the owner has reset a password in Neon, it checks that login and copies its string in Render's format
- [ ] T068 [US4] Create `ID-IT/Database/LimitedRoleTests.cs`: with the grants from `limited-roles.sql`, `identity_app` can read, add, change and delete rows in every identity table, and can't create or drop one
- [ ] T069 [US4] Try the three new scripts in `ID/tools/` against local containers, including a wrong string, a cancelled run, a second run and a conflict. Look at the screen output and the clipboard for anything secret. Commit

**Checkpoint**: the move is proven on made-up accounts

---

## Phase 8: User Story 6 - Identity is released on its own (Priority: P3) — pull request 3

- [ ] T070 [US6] Create `.github/workflows/release-api.yml` (`workflow_call`) from the steps in `.github/workflows/conference-migrate.yml`, unchanged in order and messages. Inputs: display name, area folder, solution filter, project paths and environment name. Both jobs name the environment, so its secrets apply; the callers pass `secrets: inherit`. The settings check stays before anything that touches the database
- [ ] T071 [US6] Create `.github/workflows/identity-migrate.yml` (tags `identity-migrate-*`, environment `identity-hub`) and turn `conference-migrate.yml` into a caller with its current tag, environment and concurrency group (US6-3). Check all workflow files with `actionlint` in a throwaway container
- [ ] T072 [P] [US6] Update `ai-context/hosting.md` (identity's database, a limited role per service, migrations with the full role), `.github/workflows/README.md`, and `ID/README.md` (release, settings on Render, moving accounts, first hub admin, replacing the signing key, what "Reset from parent" removes)
- [ ] T073 [US6] Follow quickstart step 3 completely. Check the diff for secrets. In `documentation/todo.md`, tick "Identity API". Run everything, commit. OWNER: approve the push and pull request 3, then merge

**Checkpoint**: identity is complete on `main` and ready to be hosted

---

## Phase 9: Identity goes live for testing (User Stories 4 and 6) — OWNER

One stage at a time, guided. No connection string, key or password in a chat, issue or screenshot. Only the testing branch
`conference-hub` is touched (FR-038, SC-010).

- [ ] T074 [US6] OWNER: quickstart 6.1 to 6.3 with `identity/tools/Initialize-IdentityDatabase.ps1` and `New-SigningKey.ps1`: the database and roles, the password of `identity_app`, the signing key
- [ ] T075 [US6] OWNER: quickstart 6.4 and 6.5: the Render service, auto-deploy off and health check `/health`, and the GitHub environment `identity-hub`, with the settings in `identity/specs/001-identity-api/contracts/configuration.md`
- [ ] T076 [US6] OWNER: quickstart 7.1: review `identity-migration-script` of the `main` commit, then approve the tag `identity-migrate-<date>`. Expect the database first, then the deploy, and `/health` with that commit. Conference isn't released (US6-3). If the settings check fails, nothing was changed; fix it before Conference uses the same workflow
- [ ] T077 [US4] OWNER: quickstart 7.2 and 7.3 with `identity/tools/Move-ConferenceAccounts.ps1`: `read` equals `added`, `skipped` is 0, 0 differences; the second run adds 0 (SC-002)
- [ ] T078 [US4] OWNER: quickstart 7.4 and 7.5: become the first hub admin with `identity/tools/Add-FirstHubAdmin.ps1`, then sign in with the old Conference password. `/me` shows both roles

**Checkpoint**: Story 4 is proven on the testing copy. Conference still uses its own sign-in

---

## Phase 10: User Story 2 - Conference accepts the hub's sign-in (Priority: P1) — pull request 4

**Goal**: Conference checks hub tokens, asks identity for speaker names, and has no sign-in code left.

**Independent Test**: quickstart steps 4 and 5, then the role walkthrough (Phase 11).

- [ ] T079 [US2] Before any change, save from `main` to `$env:TEMP`: the names of all tests in `CONF/conference.slnf`, and the migration script from quickstart step 5

### Accept hub tokens

- [ ] T080 [US2] Create `CONF-IT/Api/TestHubTokens.cs`: a key pair made once per test run, and a method that issues a token with a chosen role, user ID, name, end time, issuer and key, with names from `HubClaims`. In `CONF-IT/Api/ApiFactory.cs`, replace `Auth:SigningKey` with `HubToken:*` and `Identity:BaseUrl`. Replace `SeedUserAsync` and `LoginAsync` in `Endpoints/EndpointsApiFactory.cs`, and `IssueToken` in `Hubs/HubTestClient.cs`, with these tokens, and update every test that uses them. Assertions about Conference's own behavior don't change
- [ ] T081 [US2] In `CONF/Conference.Api/Program.cs`, call `AddHubAuthentication(configuration, "conference")`. Replace `Authentication/JwtBearerSetup.cs` with `LiveUpdatesTokenSetup.cs`, which only reads the token from the address for `/hubs`. In `Services/HttpContextCurrentUser.cs`, read `role.conference`, and add `Name` from the `name` claim to `CONF/Conference.Application/Abstractions/ICurrentUser.cs`. The policies don't change (FR-004, FR-031). Set `HubToken:Issuer` and `Identity:BaseUrl` (`http://localhost:5175`) in `appsettings.Development.json`
- [ ] T082 [US2] Create `CONF-IT/Api/Endpoints/HubSignInTests.cs`. 401: no token, expired, altered, foreign key, other issuer. 403: no role in Conference (US2-2, FR-003), a hub admin without a Conference role (US3-8), and an unknown role. Admin in another app and Host here has a Host's rights only (US2-3). Guests need no token (FR-006). A change made with a token records its `sub` as "updated by" (US2-8). Everything works without contacting identity (FR-026, SC-006)
- [ ] T083 [US2] Set `CloseOnAuthenticationExpiration` for both hubs in `CONF/Conference.Api/Program.cs`. In `CONF-IT/Api/Hubs/`, test that a connection with a token of a few seconds closes, that one with a longer token stays open, and that a new token connects again (FR-021, research R10)

### Speaker names from identity

- [ ] T084 [P] [US2] Create `CONF/Conference.Application/Abstractions/ISpeakerDirectory.cs` (lists speakers, returns a `Result`) and `CONF/Conference.Domain/Presentations/SpeakerErrors.cs` with `Speakers.Unavailable` (503)
- [ ] T085 [US2] Use it in `ListSpeakers` and `StartPresentationUpload` in `CONF/Conference.Application/Presentations/`. A Speaker's own upload takes the name from the token and doesn't call it. An Admin's upload looks up the chosen speaker. Update the tests in `CONF-UT/Application/Presentations/`, with cases for identity being away
- [ ] T086 [US2] Create `CONF/Conference.Infrastructure/Identity/IdentitySpeakerDirectory.cs`: a typed HTTP client that calls `GET /api/identity/apps/conference/people?role=Speaker` with the caller's own token and waits 20 seconds at most. No answer, a status other than 200 or an unreadable body gives `Speakers.Unavailable`, and the log has the status but never the token. Add `IdentityOptions.cs` with a startup check: `Identity:BaseUrl` is required, and `https` outside Development. Tests in `CONF-IT/Infrastructure/Identity/` with a fake message handler, and startup tests for the setting

### Remove the old sign-in

- [ ] T087 [US2] Remove from Conference (FR-030): `Conference.Domain/Users/` and `References/Access.cs`; `Conference.Application/Auth/` and the interfaces only it used; `AuthController`, `Contracts/Auth/`, `Commands/`, `AuthOptionsValidator` and the reset senders' registration in `Conference.Api`; `Security/` and the user, access, token and code repositories and configurations in `Conference.Infrastructure`; the `Auth` section in `appsettings.json`. `AccessId`, `AccessPermissions` and `AuthPolicies` stay. Remove the packages only sign-in used: JWT bearer from `Conference.Api.csproj`; JsonWebTokens and the pin from `Conference.Infrastructure.csproj`. Expect 0 warnings
- [ ] T088 [US2] Remove the sign-in tests that exist in identity. Adapt those that only used sign-in as an example: `CONF-IT/Api/Controllers/RoutingTests.cs` and `ControllerLayoutTests.cs`, `SwaggerTests.cs`, `Cors/CorsTests.cs`, and `CONF-IT/Database/AuditInterceptorTests.cs`, `UnitOfWorkTests.cs` and `ReferenceDataTests.cs`. Add a test that all 8 `/api/conference/auth/*` addresses answer 404
- [ ] T089 [US2] Generate the migration `StopUsingUserTables`, then empty `Up` and `Down` by hand, with a comment that says why and that the later removal must be written by hand (FR-033, research R8). In `CONF-IT/Database/MigrationTests.cs`: it has no operations, and after all migrations the five old tables still exist. Check for pending model changes
- [ ] T090 [US2] Compare the script with the one from T079: the only addition is the history entry, and there is no `DROP`. If there is anything else, stop and report. Compare the test names: every name that left Conference exists in identity, or its reason goes into the pull request's description

### Tools and documents

- [ ] T091 [P] [US2] In `.github/workflows/conference-ci.yml`, give the container job `HubToken__Issuer`, a throwaway public key and `Identity__BaseUrl` instead of `Auth__SigningKey`
- [ ] T092 [P] [US2] Update `CONF/tools/Test-Walkthrough.ps1`: new parameter `-Identity`; sign-in, accounts, passwords and sign-out go to identity; the owner signs in as a hub admin who is also Admin in Conference. New checks: an account without a role gets 403 in Conference, a Conference Admin who isn't a hub admin can't create accounts, and `/api/conference/auth/login` is 404. At the end it turns its test accounts off. New switch `-CheckShutOut`: turn an account off, wait 16 minutes, and expect its token, live connection and renewal to be refused (SC-005)
- [ ] T093 [P] [US2] Update `CONF/README.md` (sign-in moved, settings, first account, walkthrough, refresh of the testing copy with the unused tables), `Conference.Api.http` and the Swagger description
- [ ] T094 [US2] Prove that the tests of T082, T083 and T089 in `CONF-IT/` can fail. Run everything, build both images, and follow quickstart steps 1 to 5. Check the diff for secrets. Commit in parts: tokens, speakers, removal, migration, tools
- [ ] T095 [US2] In `documentation/todo.md`, tick "Shared JWT validation setup". OWNER: approve the push and pull request 4, then merge

**Checkpoint**: Conference on `main` has no sign-in of its own. The hosted one is still the old version

---

## Phase 11: Conference goes live with the hub's sign-in (User Stories 2 and 6) — OWNER

- [ ] T096 [US2] OWNER: quickstart 8.1 and 8.2: add the three settings from `identity/specs/001-identity-api/contracts/configuration.md` on Render and keep the old ones, review `migration-script`, then approve the tag `conference-migrate-<date>`. Expect one migration that changes nothing
- [ ] T097 [US6] OWNER: quickstart 8.3: run `apps/conference/tools/Test-Walkthrough.ps1` with both addresses. Expect `0 failed` (US6-4, SC-001, SC-003). If something fails, follow "Going back" in the quickstart and report
- [ ] T098 [US2] OWNER: quickstart 8.4 and 8.5: reset the password of `conference_app`, get its string with `identity/tools/Initialize-IdentityDatabase.ps1`, switch Conference to it, run the walkthrough again, and only then delete `Auth__SigningKey` on Render
- [ ] T099 [US6] OWNER: the final checks in `identity/specs/001-identity-api/quickstart.md` step 9: a sign-in after 20 minutes without traffic (SC-007), testing tokens refused by the old service and the other way around (FR-028), the walkthrough with `-CheckShutOut`, and nothing changed on the old service (SC-010)

**Checkpoint**: all six stories are proven on the testing services

---

## Phase 12: Polish — pull request 5

- [ ] T100 [P] Update `documentation/todo.md`: step 4 done with its date. Add to step 5: move the real accounts with the steps in `contracts/account-move.md` (FR-039), start from an empty identity database, and decide on a limit on sign-in attempts per address. Add to "Later": remove Conference's unused user tables with a migration written by hand, and look at published keys (JWKS) when there are more than three or four apps
- [ ] T101 [P] Update `documentation/architecture.md` (migration step 4), `README.md`, `CLAUDE.md` (status and next step), and the status in `identity/specs/001-identity-api/spec.md`. Read `ID/README.md` and `CONF/README.md` once more against what is really hosted (FR-046)
- [ ] T102 Tick the finished tasks in `identity/specs/001-identity-api/tasks.md`. OWNER: approve the push and pull request 5, then merge. A week later, check the used hours on Render's billing page (research R16)

---

## Dependencies & Execution Order

```text
PR 1: Phase 1 → 2 ─→ PR 2: Phase 3 (US1) → 4 (US5) → 5 (US6) ─→ PR 3: Phase 6 (US3) ─┐
                                                                     Phase 7 (US4) ──┼→ 8 (US6)
                                                                                     ┘
→ Phase 9 (OWNER: identity live) → PR 4: Phase 10 (US2) → Phase 11 (OWNER: Conference live) → PR 5: Phase 12
```

- **US1** needs the shared token check. **US5** and **US3** build on US1's accounts and sessions.
- **US4** needs identity's tables (US1), not US3. Phases 6 and 7 can be done by two people.
- **US2** can be written and merged after pull request 3, but released only after Phase 9.
- T049 comes after the merge of pull request 2. Earlier, the new required checks would block every other pull request.

### Parallel opportunities

- **Phase 2**: T002, T003, T004 and T011. Then T008, T009 and T013.
- **Phase 3**: T019 and T021; T028 next to T026 and T027; T032; T035 and T036.
- **Phases 4 and 5**: T040; T043 and T046.
- **Phase 6**: T050, T055 and T056; T060.
- **Phase 7**: T063, T066 and T067.
- **Phase 10**: T084 next to T080 to T083; T091 to T093.
- **Phase 12**: T100 and T101.

### Example: User Story 4

```text
Together:  T063 the two SQL files | T066 Add-FirstHubAdmin.ps1 | T067 roles and Initialize-IdentityDatabase.ps1
Then:      T064 tests of the move → T065 Move-ConferenceAccounts.ps1 | T068 tests of the limited role → T069 try them all
```

---

## Implementation Strategy

**MVP**: Phases 1 to 5 (pull requests 1 and 2). Identity then signs people in, and CI proves it, but only developers can use it.
The first version that matters to users is Phase 11, when one sign-in works across two services.

**One pull request at a time.** Each leaves `main` working, and Conference keeps its own sign-in until number 4. Between 2 and 4
the sign-in code exists twice. A fix in that time goes into both.

**Stop and report** if:

- Conference's test counts change in pull request 1, or a copied test only passes with a changed assertion that no task names;
- the migration script in T090 differs by more than the history entry;
- the move reports a difference or a conflict on the testing copy (T077);
- a hosted step asks for a value of production.
