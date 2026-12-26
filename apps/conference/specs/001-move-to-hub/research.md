# Research: Move Conference Ask Us into the hub

**Feature**: [spec.md](spec.md) | **Plan**: [plan.md](plan.md) | **Date**: 2026-12-16

Source: the old ARBCApps repository, branch `conf-askusdotnet2026` at commit `00cd52c`
(2026-12-18, "Merge pull request #128 … caud_OneTurnInFlight"), features 001–019. The research
was done at `28f55ee` (2026-12-10); the three PRs since then (#125, #126, #128) change only the
Angular UI and docs. `git diff 28f55ee 00cd52c -- lib api tests .github global.json .dockerignore`
is empty, so every finding below still holds.

## R1. How the code comes over

**Decision**: Copy a clean export of the tracked files at `00cd52c` (`git archive`), not the
working folder and not the git history. Bring over `lib/`, `api/`, `tests/` and the two
`.github/scripts`; adapt `.github/workflows` and the `Dockerfile`/`.dockerignore` rather than
copying them. Leave out `ui/`, `specs/`, `ai-context/`, `documentation/`, `CLAUDE.md`,
`.claude/`, `.specify/` and `ARBCApps.sln`. Record the source commit in
`apps/conference/README.md`.

**Rationale**: `git archive` takes only committed files, so no `bin/`, `obj/`, `.vs/`, local
secrets or Angular build output can slip in. The old repository is private and the hub is
public: importing its history (subtree, filter-repo) would publish every past commit,
including any secret that was ever committed and later removed.

**Alternatives considered**: `git subtree add` or `git filter-repo` to keep `blame` history
(rejected: exposes private history in a public repo); copying the working folder (rejected:
build output and per-user files).

## R2. Project and namespace names

**Decision**: Rename `ConferenceAskUs.*` to `Conference.*` (projects, assemblies, namespaces),
and `ConferenceAskUsDbContext` to `ConferenceDbContext`. Keep every migration's ID and file
name unchanged; rename only the namespaces inside them and the model snapshot class. Keep each
project's `UserSecretsId`, so developers' existing local secrets keep working.

**Rationale**: the hub's standards use `<App>.Domain` with `Conference.Domain` as the example.
EF Core's history table stores only `MigrationId` and `ProductVersion`, not the context's class
name or namespace, and the old context does not customise the history table, so it stays
`public."__EFMigrationsHistory"`. Renaming therefore leaves the recorded history valid (FR-009).
Proof: the idempotent script generated from the hub must be identical to the one generated
from the old repository (quickstart step 3).

**Alternatives considered**: keep `ConferenceAskUs.*` (rejected: every later step and every
other app would carry an exception to the naming rule).

## R3. Layout in the hub

**Decision**:

```text
apps/conference/
  Conference.Domain/  Conference.Application/  Conference.Infrastructure/  Conference.Api/
  tests/Conference.UnitTests/  tests/Conference.IntegrationTests/
  conference.slnf   README.md   specs/
```

All six projects are added to `ARBCApps2.sln` under an `apps/conference` solution folder
(tests under `apps/conference/tests`), and to `conference.slnf`.

**Rationale**: matches `apps/README.md` and the coding standards' solution-filter rule.

## R4. Test projects: four become two

**Decision**: Merge the old per-layer test projects into the hub's two projects:

| Old project (cases) | New location |
| --- | --- |
| `DomainTests` (180) | `Conference.UnitTests/Domain/` |
| `ApplicationTests` (238) | `Conference.UnitTests/Application/` |
| `InfrastructureTests/Database/` | `Conference.IntegrationTests/Database/` |
| `InfrastructureTests` outside `Database/` (JWT issuer, password hasher, secret generator, options, DI, presentations, R2 storage) | `Conference.IntegrationTests/Infrastructure/` |
| `ApiTests` (411) | `Conference.IntegrationTests/Api/` |

The two container fixtures keep their own namespaces, as the standard requires:
`Conference.IntegrationTests.Database` (`PostgresFixture`) and
`Conference.IntegrationTests.Api.Endpoints` (`EndpointsFixture`). Test doubles that exist in two
old projects (`TestIds`, `FixedTimeProvider`) stay separate, in their own namespaces. This is a
move, not a clean-up. The `[Category("Slow")]` performance test keeps its category.

**Rationale**: the standard says `UnitTests` references only Domain and Application, so the
Infrastructure tests that need no Docker cannot go there. They go to `IntegrationTests` (which
references Api and therefore Infrastructure) in a third folder, `Infrastructure/`, outside both
fixture namespaces, so they start no container.

**Fixture scope (must hold)**: NUnit runs a `[SetUpFixture]` for every test in its namespace
**and all namespaces below it**. The infrastructure tests run without Docker only because they
sit in `Conference.IntegrationTests.Infrastructure`, outside both fixture namespaces. So:

- No `[SetUpFixture]` may sit in the `Conference.IntegrationTests` root namespace, or outside
  any namespace, because it would cover every test in the project, `Infrastructure/` included.
  In the old repository both fixtures are already in sub-namespaces (`…ApiTests.Endpoints`,
  `…InfrastructureTests.Database`) and none is at a root, so the move keeps this as long as
  the renamed namespaces mirror the folders.
- A guard test in `Conference.IntegrationTests` finds every `[SetUpFixture]` type by reflection
  and fails if its namespace isn't `Conference.IntegrationTests.Database` or
  `Conference.IntegrationTests.Api.Endpoints`. Then the rule can't quietly break later.
- Check: with Docker stopped,
  `dotnet test … --filter "FullyQualifiedName~Conference.IntegrationTests.Infrastructure&FullyQualifiedName!~R2ObjectStorageTests"` passes
  (quickstart step 2).
- One class there does need Docker (found during implementation, 2026-12-24): `R2ObjectStorageTests`
  starts a MinIO container in its own `[OneTimeSetUp]`. That covers only that class, so the rule holds.

**Gap in the standard, closed in the same PR**: `coding-standards.md` names only `Database/` and
`Api/` folders for `IntegrationTests`. The Tests section changes in two places:

1. The `IntegrationTests` bullet lists all three folders: database, infrastructure and API tests
   in `Database/`, `Infrastructure/` and `Api/` folders.
2. A new bullet that explains itself: "Infrastructure tests that need no Docker go in
   `<App>.IntegrationTests/Infrastructure/` (namespace `…IntegrationTests.Infrastructure`, with
   no container fixture), because `UnitTests` doesn't reference Infrastructure. No
   `[SetUpFixture]` sits at the `…IntegrationTests` root namespace, since it would cover these
   tests too."

**Verification**: the number of tests discovered before and after is the same, and all pass
(SC-001; quickstart step 2).

## R5. Addresses

**Decision**:

- Controllers: `[Route("api/conference/[controller]")]`, so `/api/questions` becomes
  `/api/conference/questions` (full map in [contracts/http-api.md](contracts/http-api.md)).
- Live updates: `/hubs/questions` becomes `/hubs/conference/questions`, and
  `/hubs/presentation` becomes `/hubs/conference/presentation`. The origin check keeps keying on
  the `/hubs` segment, so it still covers both.
- `/health` stays at the root: it is the host's health check for Render, not a Conference
  resource.
- Request bodies, response bodies, status codes and roles are unchanged, with one exception: the
  validation message in `SaveQueueOrderCommandValidator` names `GET /api/questions/queue`, so it
  changes to the new address. The Swagger description and doc comments that name addresses change
  too.

**Rationale**: the coding standard (`api/<app>/[controller]`), and FR-003. No existing client
calls the new service, so nothing breaks. The route tests (`RoutingTests`,
`ControllerLayoutTests`) and every API test URL are updated to match.

## R6. Sign-in until the identity service exists

**Decision**: Conference keeps issuing and checking its own HS256 tokens (unchanged code). The
new service gets its **own signing key**, so its tokens and the old service's tokens are
rejected by each other (FR-016). Issuer and audience keep their defaults. The copied rows of
`users."RefreshToken"` and `users."PasswordResetCode"` are deleted on the branch (R8).

**Rationale**: extracting sign-in is migration step 4. A different key isolates **access**
tokens: an HS256 token signed with another key fails signature validation. It does not isolate
**refresh** tokens or reset codes. Those are random values looked up by a plain SHA-256 hash
(`Sha256SecretGenerator`), with no key involved, so a copied row would let an old-service refresh
token open a session on the new service. Deleting the copied rows closes that. The other
direction is already safe: production never holds the new service's rows. Recorded in Complexity
Tracking, because the constitution reserves token issuing to `identity/` (RS256).

## R7. `Result`, `ValidationBehavior`, audit interceptor

**Decision**: Stay inside Conference (`Conference.Domain/Common`,
`Conference.Application/Behaviors`, `Conference.Infrastructure/Persistence`) for this feature.

**Rationale**: moving them into `shared/` is migration step 3, its own feature. Mixing it in
would turn a move into a refactor. Recorded in Complexity Tracking (constitution III says
`Result` is defined once in `shared/`).

## R8. Database for the new service

**Decision**:

- A Neon **branch** of the production branch, in the existing Neon project, named
  `conference-hub`. The new service uses its **pooled** connection string; the migrate workflow
  uses its **direct** connection string.
- **Auto-delete (expiration) is off** for this branch. The first one was deleted within two
  days, most likely by that setting, and the service had no database until it was made again.
- Right after creating the branch, **reset the database role's password on the branch**, so
  the branch's credentials cannot open production even if someone mistypes the host. Verify
  that the production host refuses the branch credentials (quickstart step 6).
- Refresh with Neon's "Reset from parent" when fresh data is needed. This replaces the
  branch's data; nothing on the branch needs to be kept. Suspend the Render service first, then
  repeat the password check and the clean-up below before resuming it.
- **Copied sessions**: right after creating (or resetting) the branch, delete every row of
  `users."RefreshToken"` and `users."PasswordResetCode"` on the branch (R6, FR-021).
- **Personal data**: at the same time, blank the guests' names and
  churches on the branch with one `UPDATE` in Neon's SQL editor. The old repo's own notes flag
  church as sensitive personal data; the team's walkthroughs don't need it, and the hub service
  then holds no copy of it. Confirmed by the owner on 2026-12-16.

**Rationale**: the clarification chose a copy of production data. A branch is instant,
copy-on-write and free within the plan's branch limit. The production connection strings are
never stored in the hub (no secret, no setting), so FR-014 holds by construction.

**Alternatives considered**: the production database (rejected in clarification); an empty
database (rejected in clarification); a separate Neon project (rejected: the hub has one
project, and a branch is simpler).

## R9. File storage for the new service

**Decision**: A **new R2 bucket**, `conference-hub`, with its own R2 API token limited to that
bucket (Object Read & Write). The new service's `PresentationStorage__*` settings point there.
The production bucket's keys are never stored in the hub. The bucket starts empty; the team
uploads test presentations. Like the old buckets, it has a lifecycle rule that deletes objects
under `uploads/` after 1 day, because the API leaves pages of unfinished uploads to that rule.
No other prefix has an age rule: it would delete presentations still in use.

**Rationale**: presentations live entirely in R2 (`manifests/`, `presentations/`, `uploads/`,
`screen.json` at the bucket root), not in the database. The app has no key-prefix setting, so a
prefix in the production bucket would need code changes, and its token could still reach
production objects. A separate bucket with a bucket-scoped token makes FR-015 hold by
construction, with no code change.

**Pre-existing deviation carried over**: page uploads and page reads pass through the API
(`PUT …/uploads/{id}/pages/{n}`, `GET …/{id}/pages/{n}`), while `hosting.md` says files never
pass through Render. Changing that (for example to pre-signed R2 URLs) is a behaviour change for
a later feature. Recorded in Complexity Tracking.

## R10. Hosting the new service

**Decision**: A new Render web service, Docker, connected to the hub repository's `main`:

- Dockerfile `apps/conference/Conference.Api/Dockerfile`, build context the repository root.
- A root `.dockerignore` whitelist: `global.json` and the four Conference source projects (and
  later the `shared/` projects Conference uses). Tests, specs and everything else stay out.
- Auto-deploy **off**; deployed only by the migrate workflow's deploy hook. Health check path
  `/health`. A code-only change therefore also needs a `conference-migrate-*` tag; its migrate
  step applies nothing. This differs from `hosting.md` (deploy when the app's folder changes) and
  is recorded in Complexity Tracking.
- All settings from environment variables ([contracts/configuration.md](contracts/configuration.md)).
- Free tier: sleeps when idle; acceptable while only the team uses it.

**Rationale**: same pattern as the old service (proven in feature 010), with the paths
adjusted. Root context keeps `shared/` reachable for step 3. The old Dockerfile's rules carry
over: no `ARG` (Render passes secrets as build arguments), chiseled non-root runtime image.

## R11. Pull-request checks

**Decision**: One workflow, `.github/workflows/conference-ci.yml`, on `pull_request` and `push`
to `main`, **without** workflow-level path filters. Its first job, `changes`, compares the
changed files with `git diff` and outputs `conference=true` when any of these changed:
`apps/conference/**`, `shared/**`, `global.json`, `.dockerignore`, `ARBCApps2.sln`,
`.github/workflows/conference-*.yml` or `.github/scripts/**`. The other jobs run only if it is
`true`:

- `build-and-test`: restore and build `conference.slnf`; `dotnet ef migrations
  has-pending-model-changes`; run `Conference.UnitTests`, then `Conference.IntegrationTests`
  (PRs skip `Category=Slow`); test summary and results artifact.
- `api-container`: build the image, check it runs as non-root, start it with placeholder
  settings, wait for `/health`, check Swagger answers 404 (Production).
- `migration-script`: generate the idempotent script and upload it as `migration-script`, on
  PRs as well as on `main`.

**Rationale**: a workflow skipped by a path filter leaves its required check pending forever,
so the PR can never merge (the old repository avoided path filters for this reason). A **job**
skipped by `if:` counts as passed for required checks, so the checks can be required and still
skip unrelated PRs (FR-011, SC-004). `git diff` needs no third-party action. Producing the
script on PRs meets FR-010.

**Alternatives considered**: workflow-level `paths:` (rejected: blocks PRs); a third-party
paths-filter action (rejected: a new dependency with access to the repository token, for what
one `git diff` does); one hub-wide `ci.yml` (deferred: no other area has code yet).

## R12. Migrate and deploy

**Decision**: `.github/workflows/conference-migrate.yml`, triggered by a pushed
`conference-migrate-*` tag:

1. Refuse unless the tagged commit is on `main`.
2. Refuse unless the environment's secrets are set.
3. Generate the idempotent script from the tagged commit and keep it as an artifact.
4. Wait for Neon, then apply it with `psql -v ON_ERROR_STOP=1`.
5. Call the Render deploy hook with `ref=<commit>`, retrying while Render answers 202.
6. Wait until `/health` reports the tagged commit in `X-App-Commit`.

The migrate and deploy jobs run in a GitHub **environment**, `conference-hub`, that holds the
secrets `NEON_DIRECT_DATABASE_URL` (the branch's direct string) and `RENDER_DEPLOY_HOOK_URL`, and
the variable `API_URL`. The environment only accepts deployments from `conference-migrate-*`
tags. A required reviewer can be added, since the repository is public.

Left out, compared with the old workflow: publishing the web app, the `conf-live-*` marker
tags, the "unreleased changes" issue and the release summary. They exist for the Angular
release, which stays in the old repository. Revisit at cutover.

**Rationale**: keeps the proven order (migrate, then deploy, then confirm live) from features
003, 010 and 011. Environment-scoped secrets can't be read by PR runs or other workflows. At
cutover, a `conference-production` environment with the same secret names is all the workflow
needs.

## R13. Settings that change for the new service

**Decision**: Same settings keys as today. The values differ: the branch's pooled string, its
own signing key, the `conference-hub` bucket and token, and allowed origins. On Render, origins
start as `https://localhost:5173`; preview and production web addresses are added when the React
screens exist. `appsettings.Development.json` changes its allowed origin from
`http://localhost:4200` (Angular) to `http://localhost:5173` (Vite's default dev address).

**Corrected 2026-12-26**: this decision first had `http://localhost:5173` on Render too. The API
accepts `http://` origins only in Development (`UiCorsOptionsValidator`): the image stopped at
startup when tested with that value. A web app served from `http://localhost:5173` can therefore
call a local API, not the hosted one.

**Rationale**: FR-017. No code change: the old app already validates every setting at startup
(`ValidateOnStart`).

## R14. NuGet packages carried over

**Decision**: Bring the old projects' packages at their current versions. Nothing is upgraded
in this feature. They are new to the hub repository, so they needed the owner's approval
(`ai-interaction.md`): **approved by the owner on 2026-12-16**, as listed below. Any package
not in this table still needs its own approval.

| Package | Version | Used by | Why |
| --- | --- | --- | --- |
| MediatR | 12.5.0 | Application | CQRS (pinned in the standards) |
| FluentValidation, FluentValidation.DependencyInjectionExtensions | 12.2.0 | Application | Validation (standard) |
| Npgsql.EntityFrameworkCore.PostgreSQL | 10.0.3 | Infrastructure | EF Core provider (standard) |
| Microsoft.IdentityModel.JsonWebTokens | 8.19.2 | Infrastructure | Issues tokens until step 4 |
| AWSSDK.S3 | 4.1.3.1 | Infrastructure | R2 presentation storage |
| Microsoft.AspNetCore.Authentication.JwtBearer | 10.0.15 | Api | Token validation |
| Microsoft.EntityFrameworkCore.Design | 10.0.4 | Api | Migrations tooling |
| Swashbuckle.AspNetCore | 10.3.1 | Api | Swagger UI in Development |
| NUnit, NUnit3TestAdapter, NUnit.Analyzers, Microsoft.NET.Test.Sdk, coverlet.collector | 4.3.2, 5.0.0, 4.7.0, 17.14.0, 6.0.4 | both test projects | NUnit 4 (standard) |
| Testcontainers.PostgreSql | 4.16.0 | IntegrationTests | Database tests (standard) |
| Microsoft.AspNetCore.Mvc.Testing, Microsoft.AspNetCore.SignalR.Client | 10.0.14 | IntegrationTests | API and live-update tests |

## R15. Keeping the two copies in step, and the old history

**Decision**: `apps/conference/README.md` records the source commit, where specs 001–019 live
(the old repository, read-only), and the parallel-period rule (FR-019): the old repository takes
urgent fixes only, and each fix is copied to the hub within one week. Nothing in the old
repository changes (FR-018).

**Rationale**: FR-018 to FR-020. The README is where a developer opening the app looks first.
