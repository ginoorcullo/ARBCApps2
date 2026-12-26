---

description: "Task list for moving Conference Ask Us into the hub"
---

# Tasks: Move Conference Ask Us into the hub

**Input**: Design documents from `apps/conference/specs/001-move-to-hub/`

**Prerequisites**: [plan.md](plan.md), [spec.md](spec.md), [research.md](research.md),
[data-model.md](data-model.md), [contracts/](contracts/), [quickstart.md](quickstart.md)

**Tests**: The spec requires every existing test to move and pass (FR-007, SC-001), and research
R4 adds one guard test. No other new tests are written: this is a move, not a rewrite. Route
tests are updated **before** the routes change, so they fail first.

**Organization**: Tasks are grouped by user story, so each story can be finished and checked on
its own.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: can run in parallel (different files, no dependency on an unfinished task)
- **[Story]**: the user story the task belongs to (US1, US2, US3)
- Tasks run in the order they are listed. T061 to T064 were added after `/speckit-analyze`
  (2026-12-24), so their numbers are out of sequence

## Paths and names used below

- `OLD` = `c:\Users\Gino Orcullo\source\repos\Dotnet Projects\ARBCApps - Conference Questions\src`
  (old repository, branch `conf-askusdotnet2026`, commit `00cd52c`). **Read only: never edit,
  commit or tag anything there (FR-018).**
- `EXPORT` = a new, empty folder in the session scratchpad that receives the `git archive`
  export. Never inside the hub repository.
- `APP` = `apps/conference/` in the hub.
- Rules that apply to every task: no real secret in any file (placeholders only); no package
  beyond research R14 (stop and ask if one is needed); no commit, push, tag or PR unless the
  owner asks; never touch `OLD` except to read it.

---

## Phase 1: Setup (baseline and export)

**Purpose**: Record what "the same" means before anything moves, and get a clean copy of the
source.

- [X] T001 In `OLD`, confirm `git status` is clean, the branch is `conf-askusdotnet2026` and `git rev-parse HEAD` starts with `00cd52c`; stop and report if any of these differ
- [X] T002 In `OLD`, run `dotnet build ARBCApps.sln -c Release` and `dotnet test ARBCApps.sln --list-tests`; write the warning count and the test count per project (found: DomainTests 180, ApplicationTests 238, InfrastructureTests 216, ApiTests 411, total 1,045) to `baseline.txt` in the scratchpad (not in the repo)
- [X] T003 [P] In `OLD`, generate the old idempotent script with `dotnet ef migrations script --idempotent --project lib/ConferenceAskUs.Infrastructure --startup-project api/ConferenceAskUs.Api --output <scratchpad>/old-migrate.sql` (quickstart step 1; needs `dotnet-ef` 10.0.4)
- [X] T004 Export the tracked files at `00cd52c` into `EXPORT` with `git archive --format=zip 00cd52c lib api tests .github/scripts/Write-TestSummary.ps1` and `Expand-Archive` (research R1). Do not copy the working folder: it holds `bin/`, `obj/` and local files

---

## Phase 2: Foundational (blocking)

**Purpose**: Nothing enters the public hub until the export is proven free of secrets.

**⚠️ CRITICAL**: No file is copied into the hub until T005 passes.

- [X] T005 Scan every file in `EXPORT` for real secrets (FR-008): search for `Password=`, `Host=`, `postgresql://`, `postgres://`, `onrender.com/deploy`, `r2.cloudflarestorage.com`, and any non-empty value for `SigningKey`, `AccessKeyId`, `SecretAccessKey` or `ConnectionStrings`. Confirm `api/ConferenceAskUs.Api/appsettings.json` has only empty secret values and `Properties/launchSettings.json` holds only local URLs and environment names. If anything real is found, stop and report it to the owner; do not copy that file

**Checkpoint**: The export is clean. User story work can begin.

---

## Phase 3: User Story 1 - Developers work on Conference from the hub (Priority: P1) 🎯 MVP

**Goal**: Conference builds and passes its full test suite from a fresh hub clone, with hub
names, layout, addresses and solution entries, and a migration history identical to
production's.

**Independent Test**: on a fresh clone, `dotnet build apps/conference/conference.slnf` and
`dotnet test apps/conference/conference.slnf` pass with the baseline test count plus one, and the
hub's idempotent script has no diff from `old-migrate.sql` (quickstart steps 2–4).

### Rename and import the source projects

- [X] T006 [US1] In `EXPORT` (not the hub), replace text in all `.cs`, `.csproj`, `.json`, `.http` and `Dockerfile` files, case-sensitive, **in this order** (research R2, R4): `ConferenceAskUs.DomainTests` → `Conference.UnitTests.Domain`; `ConferenceAskUs.ApplicationTests` → `Conference.UnitTests.Application`; `ConferenceAskUs.InfrastructureTests.Database` → `Conference.IntegrationTests.Database`; `ConferenceAskUs.InfrastructureTests` → `Conference.IntegrationTests.Infrastructure`; `ConferenceAskUs.ApiTests` → `Conference.IntegrationTests.Api`; then `ConferenceAskUs` → `Conference`. The last one also renames `ConferenceAskUsDbContext` to `ConferenceDbContext`, the snapshot class, the `QuestionSubmitLimiter` logger name, and the entity-name strings such as `"ConferenceAskUs.Domain.References.Access"` inside the migration `.Designer.cs` and snapshot files (needed so the model snapshot matches the renamed types). Leave the lowercase issuer `conference-askus-api` and every `UserSecretsId` unchanged
- [X] T007 [US1] In `EXPORT`, rename files: `ConferenceAskUsDbContext.cs` → `ConferenceDbContext.cs`, `Migrations/ConferenceAskUsDbContextModelSnapshot.cs` → `ConferenceDbContextModelSnapshot.cs`, each `ConferenceAskUs.*.csproj` → `Conference.*.csproj`, and `ConferenceAskUs.Api.http` → `Conference.Api.http`. Keep all nine migration file names (`20261105152803_InitialCreate` … `20261130001110_AddCoHostAndSpeakerAccess`) unchanged
- [X] T008 [P] [US1] Copy `EXPORT/lib/ConferenceAskUs.Domain/` (renamed contents) to `apps/conference/Conference.Domain/`
- [X] T009 [P] [US1] Copy `EXPORT/lib/ConferenceAskUs.Application/` to `apps/conference/Conference.Application/` and set its `ProjectReference` to `..\Conference.Domain\Conference.Domain.csproj` in `apps/conference/Conference.Application/Conference.Application.csproj`
- [X] T010 [P] [US1] Copy `EXPORT/lib/ConferenceAskUs.Infrastructure/` (including `Persistence/Migrations/`: 9 migrations, their designers and the snapshot) to `apps/conference/Conference.Infrastructure/`, and set its references to `..\Conference.Application\Conference.Application.csproj` and `..\Conference.Domain\Conference.Domain.csproj` in `Conference.Infrastructure.csproj`
- [X] T011 [P] [US1] Copy `EXPORT/api/ConferenceAskUs.Api/` to `apps/conference/Conference.Api/` (including `Dockerfile`, `Conference.Api.http`, `appsettings*.json`, `Properties/launchSettings.json`), and set its references to `..\Conference.Application\Conference.Application.csproj` and `..\Conference.Infrastructure\Conference.Infrastructure.csproj` in `Conference.Api.csproj`. Keep its `UserSecretsId` unchanged
- [X] T012 [US1] Search `apps/conference/` (excluding `specs/`) for `ConferenceAskUs`: expect 0 hits except the lowercase issuer `conference-askus-api`. Check every `ProjectReference` under `APP` resolves inside `APP` (FR-006)

### Merge the four test projects into two

- [X] T013 [P] [US1] Create `apps/conference/tests/Conference.UnitTests/Conference.UnitTests.csproj` with the old `DomainTests`/`ApplicationTests` settings (`net10.0`, `LangVersion latest`, `ImplicitUsings`, `Nullable`, `IsPackable false`, `<Using Include="NUnit.Framework" />`), packages coverlet.collector 6.0.4, Microsoft.NET.Test.Sdk 17.14.0, NUnit 4.3.2, NUnit.Analyzers 4.7.0, NUnit3TestAdapter 5.0.0, and references to `..\..\Conference.Domain\Conference.Domain.csproj` and `..\..\Conference.Application\Conference.Application.csproj` **only**
- [X] T014 [P] [US1] Copy `EXPORT/tests/ConferenceAskUs.DomainTests/` folders (`Common`, `Presentations`, `Questions`, `References`, `TestDoubles`, `Users`) to `apps/conference/tests/Conference.UnitTests/Domain/` (namespace `Conference.UnitTests.Domain.*`)
- [X] T015 [P] [US1] Copy `EXPORT/tests/ConferenceAskUs.ApplicationTests/` folders (`Auth`, `Behaviors`, `Display`, `Fakes`, `Presentations`, `Questions`) to `apps/conference/tests/Conference.UnitTests/Application/` (namespace `Conference.UnitTests.Application.*`)
- [X] T016 [P] [US1] Create `apps/conference/tests/Conference.IntegrationTests/Conference.IntegrationTests.csproj` with the same settings as T013, packages coverlet.collector 6.0.4, Microsoft.NET.Test.Sdk 17.14.0, NUnit 4.3.2, NUnit.Analyzers 4.7.0, NUnit3TestAdapter 5.0.0, Testcontainers.PostgreSql 4.16.0, Microsoft.AspNetCore.Mvc.Testing 10.0.14, Microsoft.AspNetCore.SignalR.Client 10.0.14, and one reference to `..\..\Conference.Api\Conference.Api.csproj`
- [X] T017 [P] [US1] Copy `EXPORT/tests/ConferenceAskUs.InfrastructureTests/Database/` to `apps/conference/tests/Conference.IntegrationTests/Database/` (namespace `Conference.IntegrationTests.Database`; holds `PostgresFixture`, the `[SetUpFixture]` that starts the container)
- [X] T018 [P] [US1] Copy the rest of `EXPORT/tests/ConferenceAskUs.InfrastructureTests/` (`DatabaseOptionsTests.cs`, `DependencyInjectionTests.cs`, `JwtAccessTokenIssuerTests.cs`, `PasswordHasherTests.cs`, `PasswordResetSenderTests.cs`, `Sha256SecretGeneratorTests.cs`, `Presentations/`, `TestDoubles/`) to `apps/conference/tests/Conference.IntegrationTests/Infrastructure/` (namespace `Conference.IntegrationTests.Infrastructure.*`, no container fixture)
- [X] T019 [P] [US1] Copy `EXPORT/tests/ConferenceAskUs.ApiTests/` (`ApiFactory.cs`, `Controllers/`, `Cors/`, `Endpoints/`, `Hosting/`, `Http/`, `Hubs/`, `RateLimiting/` and the root test files) to `apps/conference/tests/Conference.IntegrationTests/Api/` (namespace `Conference.IntegrationTests.Api.*`; `EndpointsFixture` stays in `Conference.IntegrationTests.Api.Endpoints`)
- [X] T020 [US1] Make every test file's namespace match its folder under the new project, and fix `using` lines the merge breaks (for example `Database/` files that used the old root namespace's `TestDoubles`). Keep the duplicate helpers `TestIds` and `FixedTimeProvider` as separate classes in their own namespaces; do not merge them (research R4). Confirm exactly two `[SetUpFixture]` types exist, in `Conference.IntegrationTests.Database` and `Conference.IntegrationTests.Api.Endpoints`, and none at the `Conference.IntegrationTests` root or outside a namespace. In `Api/RateLimiting/QuestionSubmitLimitTests.cs`, `ShippedDefaults()` finds the repo root by `ARBCApps.sln` and reads `api/<project>/appsettings.json`: change it to look for `ARBCApps2.sln` (also in the assert message) and read `apps/conference/Conference.Api/appsettings.json`
- [X] T021 [US1] Add the guard test `apps/conference/tests/Conference.IntegrationTests/SetUpFixtureScopeTests.cs` in namespace `Conference.IntegrationTests` (no fixture covers it, so it runs without Docker): find every type in the test assembly with `[SetUpFixture]` by reflection, and assert the set of their namespaces is exactly `{ "Conference.IntegrationTests.Database", "Conference.IntegrationTests.Api.Endpoints" }` (a null namespace fails). Follow the old tests' style (XML doc comment on the public class, explicit types, file-scoped namespace)

### Solution and filter

- [X] T022 [US1] Add the four source projects to `ARBCApps2.sln` with `dotnet sln ARBCApps2.sln add --solution-folder apps/conference …` and the two test projects with `--solution-folder apps/conference/tests`; check the nesting shows as `apps` › `conference` › `tests`
- [X] T023 [US1] Create `apps/conference/conference.slnf` with `"path": "..\\..\\ARBCApps2.sln"` and the six project paths relative to the solution (`apps\\conference\\Conference.Domain\\Conference.Domain.csproj`, … `apps\\conference\\tests\\Conference.IntegrationTests\\Conference.IntegrationTests.csproj`)
- [X] T024 [US1] Run `dotnet build apps/conference/conference.slnf -c Release`: 0 errors and no more warnings than `baseline.txt` records. Then `dotnet test apps/conference/tests/Conference.UnitTests` and `dotnet test apps/conference/tests/Conference.IntegrationTests` (Docker running): all pass, and the discovered count equals the baseline total plus 1 (the guard test). Nothing is `[Ignore]`d or `[Explicit]`

### Per-app addresses (FR-003, contracts/http-api.md)

- [X] T025 [US1] Update the tests first, so they fail before the change, all under `apps/conference/tests/Conference.IntegrationTests/Api/`: in `Controllers/RoutingTests.cs` and `ControllerLayoutTests.cs`, expect the `api/conference/[controller]` route template; in every file that contains `/api/` (20 files, including `Endpoints/EndpointsApiFactory.cs`; find them by search, not from memory), change `/api/…` to `/api/conference/…`. The hub tests use the `HubPath` constants, so they would not notice a wrong path: add an assertion to one existing test in `Hubs/QuestionsHubTests.cs` that `LiveUpdatesSetup.HubPath` is `/hubs/conference/questions`, and to one in `Hubs/PresentationHubTests.cs` that `PresentationLiveSetup.HubPath` is `/hubs/conference/presentation` (no new test cases, so the count stays the same). Leave `/health` and `/swagger` unchanged. Run the API tests and confirm the route and hub path assertions fail
- [X] T026 [P] [US1] In every controller in `apps/conference/Conference.Api/Controllers/`, change `[Route("api/[controller]")]` to `[Route("api/conference/[controller]")]`; leave action routes unchanged
- [X] T027 [P] [US1] Set `HubPath` to `/hubs/conference/questions` in `apps/conference/Conference.Api/Hubs/LiveUpdatesSetup.cs`, and to `LiveUpdatesSetup.HubsSegment + "/conference/presentation"` in `Hubs/PresentationLiveSetup.cs`. Leave `HubsSegment` as `/hubs`: the origin check and the `access_token` query handling key on it, so they still cover both hubs (research R5). Update the doc comment in `Hubs/PresentationHub.cs` if needed
- [X] T028 [P] [US1] In `apps/conference/Conference.Api/appsettings.Development.json`, change `Cors:AllowedOrigins` from `http://localhost:4200` to `http://localhost:5173` (research R13), and the same origin in `apps/conference/tests/Conference.IntegrationTests/Api/Cors/UiCorsOptionsTests.cs`
- [X] T029 [P] [US1] Update every request in `apps/conference/Conference.Api/Conference.Api.http` to the `/api/conference/…` addresses, and its three `http://localhost:4200` lines (the CORS requests) to `http://localhost:5173`
- [X] T061 [US1] After T026 to T029, update the old addresses that are only text: the validation message in `apps/conference/Conference.Application/Questions/SaveQueueOrder/SaveQueueOrderCommandValidator.cs` (now `GET /api/conference/questions/queue`; clients see it), the Swagger description in `apps/conference/Conference.Api/Program.cs`, and the doc comments in `Conference.Api/Contracts/` and `Controllers/DisplayController.cs`. Also fix the `dotnet run --project` path in the `Program.cs` comment. Then search `APP` (excluding `specs/`) for `/api/` not followed by `conference/`, and for `localhost:4200`: expect 0 hits
- [X] T030 [US1] Rerun both test projects: all pass, same count as T024

### History, boundaries and secrets

- [X] T031 [US1] Run `dotnet ef migrations has-pending-model-changes --project apps/conference/Conference.Infrastructure --startup-project apps/conference/Conference.Api` (expect "No changes have been made to the model"), then generate `<scratchpad>/hub-migrate.sql` the same way and `git diff --no-index` it against `old-migrate.sql`: expect **no diff** (FR-004, FR-009, quickstart step 3). If they differ, stop and report
- [X] T032 [US1] Stop Docker and run `dotnet test apps/conference/tests/Conference.IntegrationTests --filter "FullyQualifiedName~Conference.IntegrationTests.Infrastructure"`: it passes, proving no container fixture covers those tests (research R4). Restart Docker afterwards. Done 2026-12-24 without stopping Docker: `docker events` showed 0 containers created by the 112 tests outside `R2ObjectStorageTests`, which starts its own MinIO container (research R4)
- [X] T033 [US1] Secret check of everything new under `APP` (quickstart step 4): no `Password=`, `postgresql://`, `onrender.com/deploy`, non-empty `SigningKey`, R2 keys or connection strings; `appsettings.json` placeholders stay empty

### Developer README

- [X] T034 [US1] Write `apps/conference/README.md`: what Conference is; the folder layout; prerequisites (.NET SDK per `global.json`, Docker, `dotnet-ef` 10.0.4); local run with `dotnet user-secrets` on `Conference.Api` using placeholder values only (`<local connection string>`, `<any random key>`; `PresentationStorage:*` optional in Development); build and test commands with the filter, including "UnitTests alone needs no Docker"; the source (old repository, branch `conf-askusdotnet2026`, commit `00cd52c`); where specs 001–019 live (old repository, read-only); the parallel-period rule (FR-019: the old repository takes urgent fixes only, each copied here within one week). Leave a "Deploy" heading for T044

**Checkpoint**: US1 is done. Conference builds and tests from the hub with hub names and
addresses, and its database history is proven identical.

---

## Phase 4: User Story 2 - Every Conference change is checked automatically (Priority: P2)

**Goal**: PRs that touch Conference (or `shared/`) build, test, check the container and produce
the migration script; other PRs skip those jobs and stay mergeable.

**Independent Test**: the feature PR runs all four jobs green; after merge, a Markdown-only
PR outside `apps/conference/` runs only `Conference – detect changes` (quickstart step 5).

### Container image (needed by the CI `api-container` job and by US3)

- [X] T035 [P] [US2] Adapt `apps/conference/Conference.Api/Dockerfile` for the repository-root build context (research R10): copy `global.json` and the four `apps/conference/Conference.*/Conference.*.csproj` files for the restore step, restore `apps/conference/Conference.Api/Conference.Api.csproj`, copy the four source folders, publish, `ENTRYPOINT ["dotnet", "Conference.Api.dll"]`. Keep the old file's rules: no `ARG`, chiseled non-root runtime image, `PORT` binding
- [X] T036 [P] [US2] Create the root `.dockerignore` as a whitelist, modelled on the old one: `*`, then `!global.json`, `!apps/conference/Conference.Domain/`, `!apps/conference/Conference.Application/`, `!apps/conference/Conference.Infrastructure/`, `!apps/conference/Conference.Api/`, then re-exclude `**/bin/`, `**/obj/`, `**/*.user` and `apps/conference/Conference.Api/Dockerfile`, with a comment explaining the whitelist and that `shared/` folders are added in step 3
- [X] T037 [US2] Build and smoke-run locally: `docker build -f apps/conference/Conference.Api/Dockerfile -t conference-api .` from the repo root; check the image user is non-root (the old CI's `docker image inspect` check); run with `ASPNETCORE_ENVIRONMENT=Production`, `PORT=10000` and placeholder settings like the old CI (no real values); `GET /health` returns 200 and `GET /swagger/index.html` returns 404

### Workflow

- [X] T038 [P] [US2] Copy `EXPORT/.github/scripts/Write-TestSummary.ps1` unchanged to `.github/scripts/Write-TestSummary.ps1`
- [X] T039 [US2] Create `.github/workflows/conference-ci.yml` from `OLD/.github/workflows/conference-askus-ci.yml`, following [contracts/workflows.md](contracts/workflows.md) exactly: triggers `pull_request` and `push` to `main`, no `paths`, `permissions: contents: read`, no secrets, per-PR concurrency that never cancels push runs. Jobs and names: `changes` "Conference – detect changes" (checkout with full history; `git diff --name-only` against the PR base or `github.event.before`; treat a missing base as changed; output `conference=true` for `apps/conference/**`, `shared/**`, `global.json`, `.dockerignore`, `ARBCApps2.sln`, `.github/workflows/conference-*.yml`, `.github/scripts/**`), `build-and-test` "Conference – build and test", `api-container` "Conference – API container", `migration-script` "Conference – migration script" (after `build-and-test`, artifact `migration-script`, on PRs and on `main`). All three run only `if: needs.changes.outputs.conference == 'true'`. Use `apps/conference/conference.slnf` and the new project paths; PRs filter `TestCategory!=Slow`. Pin actions the same way the old workflow does
- [X] T040 [US2] Review `conference-ci.yml` against the contract: the four job names match character for character (including the en dash), no step reads a secret or connects to a hosted database (FR-012), and the API container step uses placeholder values only

### After merge (not done by `/speckit-implement`)

- [X] T063 [US2] OWNER: right after the feature PR merges, add `Conference – detect changes`, `Conference – build and test` and `Conference – API container` as required checks in `main`'s ruleset ([contracts/workflows.md](contracts/workflows.md)), so a failing check blocks merging (US2 scenario 1). Done 2026-12-24
- [X] T064 [US2] After T063, and only when the owner asks for the PR, open a throwaway PR from `main` that changes one Markdown file outside `apps/conference/` (quickstart step 5.3): only `Conference – detect changes` runs, the other jobs show as skipped, and the PR is mergeable (FR-011). Close it without merging. This cannot be checked earlier, because `main` has no Conference workflow until the feature PR merges. Done 2026-12-26 with PR #11, a real one-line docs change instead of a throwaway

**Checkpoint**: US2 is ready to verify on the PR (T055), then after merge (T063, T064).

---

## Phase 5: User Story 3 - Conference runs from the hub as its own service (Priority: P3)

**Goal**: a tag-triggered workflow migrates the Neon branch and deploys the new Render service,
which runs every flow on a copy of production data, isolated from the old service.

**Independent Test**: quickstart steps 7–10 after merge: the first migrate applies 0 changes,
every role's walkthrough passes, tokens and origins are isolated, and the old setup is
unchanged.

### Code and docs (done by the agent, before merge)

- [X] T041 [US3] Create `.github/workflows/conference-migrate.yml` from `OLD/.github/workflows/conference-askus-migrate.yml`, following [contracts/workflows.md](contracts/workflows.md) and research R12: trigger on push of tags `conference-migrate-*`; concurrency group `conference-release`, never cancelled; jobs `migrate-database` "Conference – migrate database" and `deploy-api` "Conference – deploy API", both in environment `conference-hub`. Steps: refuse unless the tagged commit is on `main`; refuse unless `NEON_DIRECT_DATABASE_URL`, `RENDER_DEPLOY_HOOK_URL` and `API_URL` are set; generate the idempotent script (artifact `applied-migration-script`); wait for Neon; `psql -v ON_ERROR_STOP=1`; deploy hook with `ref=<commit>`, retrying on 202 for up to about 10 minutes; wait up to 15 minutes for `X-App-Commit` = commit at `API_URL/health`. Drop the UI publish, `conf-live-*` markers, unreleased-changes issue and release summary
- [X] T042 [US3] Review `conference-migrate.yml`: secrets are only read through `secrets.*`/`vars.*` and never echoed; no production value or old deploy hook appears; names match the contract
- [x] T043 [P] [US3] Check that the clean-up SQL fits the schema. Done 2026-12-24 against the old migrations at `00cd52c`: `AskedBy` is nullable, `OtherDetails` is `jsonb`; recorded in [data-model.md](data-model.md)
- [X] T044 [US3] Fill the "Deploy" section of `apps/conference/README.md`: the new service runs next to the old one until cutover; the settings it needs (names only, from [contracts/configuration.md](contracts/configuration.md), placeholder values); the one-time hosted setup (link to quickstart step 6); how to migrate and deploy (push `conference-migrate-<date>` on a commit on `main`); and that production credentials are never stored in the hub. Say plainly that merging deploys nothing: a code-only change also needs a tag (plan, Complexity Tracking). Include the refresh steps: suspend the Render service, "Reset from parent", repeat the branch password check (quickstart step 6.1), run the clean-up SQL, resume

### Hosted setup and validation (owner, after merge — not done by `/speckit-implement`)

- [X] T045 [US3] OWNER: sign in to the old service with a team account and keep that refresh token, unused and outside the repo, for T052. Then in Neon, create branch `conference-hub` from production, reset the role's password **on the branch**, and confirm `psql` with the branch credentials against the **production** host fails to authenticate (quickstart step 6.1, FR-014). Done 2026-12-26: made a second time, because the first branch was deleted within two days; auto-delete is now off
- [X] T046 [US3] OWNER: run the clean-up statements from [data-model.md](data-model.md) with the **branch** selected, before T048 starts the service: blank guest names and churches, delete all rows of `users."RefreshToken"` and `users."PasswordResetCode"` (FR-016, FR-021). Confirm the three counts in quickstart step 6.2 are 0 on the branch and production still has its rows. Repeat after every "Reset from parent". Done 2026-12-26
- [X] T047 [US3] OWNER: in Cloudflare, create R2 bucket `conference-hub` and an API token limited to it (Object Read & Write); confirm the token cannot list the production bucket (quickstart step 6.3, FR-015). Done 2026-12-25: 200 on `conference-hub`, 403 on both old buckets. A 1-day lifecycle rule on `uploads/` was added to the step
- [X] T048 [US3] OWNER: in Render, create the web service from the hub repo (Docker, Dockerfile `apps/conference/Conference.Api/Dockerfile`, context root, auto-deploy off, health check `/health`) with the environment variables in [contracts/configuration.md](contracts/configuration.md), including a new `Auth__SigningKey` and `Cors__AllowedOrigins__0=https://localhost:5173`; copy its deploy hook (quickstart step 6.4). Done 2026-12-26. Corrected on the way: the plan's `http://` origin stops the API at startup outside Development, and the account ID is only the ID, not the bucket's whole address
- [X] T049 [US3] OWNER: in GitHub, create environment `conference-hub` limited to tags `conference-migrate-*`, add `NEON_DIRECT_DATABASE_URL`, `RENDER_DEPLOY_HOOK_URL` and variable `API_URL` (quickstart step 6.5). The required checks are T063. Done 2026-12-26
- [X] T050 [US3] OWNER: on the branch, check `SELECT count(*) FROM public."__EFMigrationsHistory"` is 9; push `conference-migrate-<date>` on the merged commit; confirm the run succeeds, the count is still 9 (SC-003), and `/health` returns `X-App-Commit` with that commit (quickstart step 7). Done 2026-12-26: tag `conference-migrate-2026-12-26` on `93921ff`, count still 9
- [X] T051 [US3] OWNER: walk through every role with `apps/conference/Conference.Api/Conference.Api.http` against `API_URL`, plus the WebSocket check on `/hubs/conference/questions`, using the table in quickstart step 8 (FR-001 to FR-003, SC-005); presentation object keys appear only in `conference-hub`. Done 2026-12-26 with a script that sends the same requests: 41 of 41 checks passed
- [X] T052 [US3] OWNER: isolation checks from quickstart step 9: old-service token → 401 on the new `/api/conference/auth/me` and the reverse; the old-service refresh token saved in T045 → 401 on the new `/api/conference/auth/refresh-token` (FR-016); preflight from `https://arbc-askus.netlify.app` gets no `Access-Control-Allow-Origin` (FR-017); production bucket object count and production `__EFMigrationsHistory` count unchanged (FR-014, FR-015). Done 2026-12-26. For the bucket, the owner looked for the test presentation's ID in the production bucket instead of comparing counts: it wasn't there
- [X] T053 [US3] OWNER: old setup unchanged (quickstart step 10, FR-018, SC-006): no new commits or tags in the old repository; the Angular site still submits, queues and shows a question. Done 2026-12-26: old repository still at `00cd52c` with 24 tags

**Checkpoint**: all three stories work; the new service is proven isolated.

---

## Phase 6: Polish and cross-cutting documentation

**Purpose**: Keep the standards and hub docs consistent with what now exists (constitution
Governance), and prepare the PR.

- [X] T054 [P] Update `ai-context/coding-standards.md`, Tests section (research R4): change the `<App>.IntegrationTests` bullet to "database, infrastructure and API tests, in `Database/`, `Infrastructure/` and `Api/` folders"; add after the `[SetUpFixture]` bullet: "Infrastructure tests that need no Docker go in `<App>.IntegrationTests/Infrastructure/` (namespace `…IntegrationTests.Infrastructure`, with no container fixture), because `UnitTests` doesn't reference Infrastructure. No `[SetUpFixture]` sits at the `…IntegrationTests` root namespace, since it would cover these tests too."
- [X] T056 [P] Update `apps/README.md`: Conference exists in `apps/conference/` (not only planned), and the `<App>.IntegrationTests/` line reads "database, infrastructure and API tests, needs Docker"
- [X] T057 [P] Update `.github/workflows/README.md`: list `conference-ci.yml` (PR and `main` checks, required check names) and `conference-migrate.yml` (tag `conference-migrate-*`, environment `conference-hub`)
- [X] T058 [P] Update `documentation/architecture.md`, "Migration from ARBCApps": mark step 2 done and note that Conference runs as a separate hub service on a Neon branch and its own R2 bucket until cutover (planned with step 5)
- [X] T059 [P] Update `CLAUDE.md`, "Project status": Now = Conference moved into `apps/conference/` with CI and migrate workflows; Next = shared libraries (step 3), then identity (step 4)
- [X] T060 Final review: `git status` shows only the files this feature names; scan the whole diff and all untracked files for secrets one more time (SC-007); `dotnet build` and both test projects pass once more. Then stop and report to the owner. Commit, push and open the PR only when the owner asks (PR links `apps/conference/specs/001-move-to-hub/`)
- [X] T062 After the owner has asked for the commit, clone the branch into a new, empty folder outside the repo and follow `apps/conference/README.md` alone: build and run both test projects. Record the time from clone to passing run (SC-002, target under 30 minutes) and fix any README gap found. Done 2026-12-24: 1 min 47 s, on a machine that already had .NET, Docker and the NuGet packages; no README gap found
- [X] T055 Verify US2 on the feature PR, once the owner has asked for it to be pushed and opened (quickstart step 5.1): the four jobs pass within 15 minutes, the `migration-script` artifact matches `hub-migrate.sql`, and no log shows a secret. The docs-only PR check is T064, after merge. Done 2026-12-24 on PR #10

---

## Dependencies and execution order

### Phase dependencies

- **Setup (Phase 1)**: none. T002 and T003 need `OLD` only.
- **Foundational (Phase 2)**: needs T004. Blocks every story.
- **US1 (Phase 3)**: needs Phase 2.
- **US2 (Phase 4)**: needs US1 (it builds and tests the moved projects and image).
- **US3 (Phase 5)**: T041, T042 and T044 need US1 and T035–T036 (the image). T045–T053 need the
  PR merged (the migrate tag must point at a commit on `main`). T046 comes before T048.
- **Polish (Phase 6)**: T054, T056–T059 can start after US1. Then T060 → owner asks for the commit
  → T062 → owner asks for the PR → T055.
- **After merge**: T063 → T064 (US2), and T045–T053 (US3).

### Inside US1

- T006 → T007 → T008–T011 (parallel) → T012.
- T013–T019 (parallel, after T007) → T020 → T021.
- T022 → T023 → T024.
- T025 → T026–T029 (parallel) → T061 → T030.
- T031–T033 after T030. T034 any time after T023.

### Story independence

- US1 stands alone: the MVP is "Conference lives and tests in the hub".
- US2 adds checks on top of US1; it changes no Conference C# code.
- US3 adds the migrate workflow and README section before merge, and the owner's hosted
  steps after it; it changes no Conference code either.

## Parallel examples

```text
# US1, after T007: copy the four source projects at once
T008 Conference.Domain   T009 Conference.Application   T010 Conference.Infrastructure   T011 Conference.Api

# US1, after T007: build both test projects at once
T013 UnitTests.csproj   T014 Domain/   T015 Application/
T016 IntegrationTests.csproj   T017 Database/   T018 Infrastructure/   T019 Api/

# US1, after T025: the address changes touch different files
T026 controllers   T027 hubs   T028 appsettings.Development.json   T029 Conference.Api.http

# US2: image and scripts
T035 Dockerfile   T036 .dockerignore   T038 Write-TestSummary.ps1

# Polish: docs
T054 coding-standards.md   T056 apps/README.md   T057 workflows/README.md   T058 architecture.md   T059 CLAUDE.md
```

## Implementation strategy

### MVP first (US1)

1. Phase 1 and Phase 2: baseline, export, secret scan.
2. Phase 3: import, merge tests, solution, addresses, history check, README.
3. **Stop and validate**: quickstart steps 2–4. The team can work on Conference from the hub.

### Then

4. US2: Dockerfile, `.dockerignore`, CI workflow → verified on the PR.
5. US3 (code part): migrate workflow, scrub check, README deploy section.
6. Polish: standards and hub docs, final review → hand over for commit and PR.
7. After merge: T063 and T064, then the owner runs T045–T053.

## Notes

- `[P]` = different files, no dependency on an unfinished task.
- Each phase leaves the branch building and its tests passing (plan, Implementation order).
- Never edit `OLD`. Never write a real secret. Never add a package outside research R14 without
  asking.
- Commit only when the owner asks; a natural point is after each checkpoint.
