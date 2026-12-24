# Implementation Plan: Move Conference Ask Us into the hub

**Branch**: `conference/move-to-hub` | **Date**: 2026-12-16 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `apps/conference/specs/001-move-to-hub/spec.md`

## Summary

Bring the Conference Ask Us back end (four projects, nine migrations, 1,045 tests) from the
old repository's `conf-askusdotnet2026` branch (`00cd52c`) into `apps/conference/`. Rename it
to the hub's `Conference.*` names, move its routes under `api/conference/`, and merge its four
test projects into the hub's two. Add path-aware pull-request checks and a tag-triggered
migrate-and-deploy workflow. Run it as a **new** Render service on a Neon branch of production
data and its own R2 bucket, so the old service, its Angular site and the production data stay
untouched. Behaviour is unchanged: no new features, no schema change, no package upgrades.

## Technical Context

**Language/Version**: C# on .NET 10 (SDK 10.0.100, `rollForward: latestFeature`), `Nullable`
and `ImplicitUsings` enabled

**Primary Dependencies**: ASP.NET Core controllers and SignalR, MediatR 12.5.0, FluentValidation
12.2.0, EF Core 10 with Npgsql 10.0.3, JwtBearer 10.0.15, AWSSDK.S3 4.1.3.1, Swashbuckle 10.3.1.
All carried over at their current versions ([research.md](research.md) R14; approved 2026-12-16)

**Storage**: Neon PostgreSQL (schemas `reference`, `users`, `question`); the new service uses
the `conference-hub` branch. Cloudflare R2 for presentations; the new service uses the
`conference-hub` bucket

**Testing**: NUnit 4, Testcontainers PostgreSQL, `WebApplicationFactory`, SignalR client;
`Conference.UnitTests` (no Docker) and `Conference.IntegrationTests` (Docker)

**Target Platform**: Linux container on Render (chiseled ASP.NET 10 image, non-root); GitHub
Actions `ubuntu-latest`

**Project Type**: Web service (REST + WebSockets), one app inside the hub monorepo

**Performance Goals**: Same as the old service (no change). CI feedback in under 15 minutes
(SC-004)

**Constraints**: Zero changes to the old repository, old service, production database or
production bucket (FR-018). No production credentials anywhere in the hub. Identical migration
history (FR-009). Public repository: no secrets in any file

**Scale/Scope**: 393 C# files (tests included) and 1,045 test cases moved; 31 endpoints and 2
hubs re-addressed; 2 workflows added; 1 Render service, 1 Neon branch and 1 R2 bucket created by
the owner

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle / rule | Status | Notes |
| --- | --- | --- |
| I. App independence | Pass | Everything under `apps/conference/`; no other app exists or is referenced; own schemas and migrations |
| II. Clean Architecture and CQRS | Pass | Carried over: Domain → Application → Infrastructure → Api, one MediatR handler per use case, EF Core only in Infrastructure, thin controllers with DTOs |
| III. Explicit results, validated input | **Justified deviation** | `Result`/`Error` and `ValidationBehavior` stay in Conference, not `shared/`, until migration step 3 (Complexity Tracking) |
| IV. Tested behaviour | Pass | All tests move; route tests updated; same count enforced; database tests on Testcontainers only; CI required before merge |
| V. Secure by default | **Justified deviation** | Conference still issues its own HS256 tokens until identity exists (step 4). Secrets only in Render, GitHub environment and user-secrets; explicit `[AllowAnonymous]`; CORS allow-list from settings |
| VI. Simplicity first | **Justified** | A second Render service, a Neon branch and an R2 bucket are extra infrastructure, needed to leave production untouched (spec clarification). 17 packages carried over, approved by the owner on 2026-12-16. No new package beyond what the old app uses |
| Platform: migrations | Pass | Committed, unchanged, applied only by `conference-migrate-*` from CI, never at startup |
| Platform: hosting | **Justified deviation** | Presentation pages still pass through the API instead of going straight to R2 (carried over; later feature). The API deploys only from a `conference-migrate-*` tag, not on every folder change (`hosting.md`) |
| Workflow: branch, PR, plan approval | Pass | `conference/move-to-hub`; this plan is the written plan for a large change |
| Feature documentation | Pass | Spec, plan and tasks in `apps/conference/specs/001-move-to-hub/`; README links the old specs 001–019 |

**Post-design re-check (after Phase 1)**: unchanged. The contracts add no endpoint, schema or
package. Two design choices make FR-014 and FR-015 hold by construction: the production
credentials are never stored in the hub, and the bucket token is limited to one bucket.

## Project Structure

### Documentation (this feature)

```text
apps/conference/specs/001-move-to-hub/
├── spec.md
├── plan.md              # this file
├── research.md          # R1–R15: decisions and reasons
├── data-model.md        # existing schemas, migration IDs, R2 layout, branch scrub
├── quickstart.md        # validation run, steps 1–10
├── contracts/
│   ├── http-api.md      # old → new addresses, roles
│   ├── configuration.md # settings of the new service, GitHub environment
│   └── workflows.md     # CI and migrate job names, triggers, required checks
├── checklists/requirements.md
└── tasks.md             # /speckit-tasks (not created here)
```

### Source Code (repository root)

```text
apps/conference/
├── README.md                          # run, test, settings, deploy; source commit; old specs; FR-019 rule
├── conference.slnf                    # the six Conference projects
├── Conference.Domain/                 # from lib/ConferenceAskUs.Domain
├── Conference.Application/            # from lib/ConferenceAskUs.Application
├── Conference.Infrastructure/         # from lib/ConferenceAskUs.Infrastructure (Persistence/Migrations: 9 + snapshot)
├── Conference.Api/                    # from api/ConferenceAskUs.Api
│   ├── Dockerfile                     # paths adjusted for the hub root context
│   └── Conference.Api.http            # updated to /api/conference/…
└── tests/
    ├── Conference.UnitTests/
    │   ├── Domain/                    # from DomainTests
    │   └── Application/               # from ApplicationTests
    └── Conference.IntegrationTests/
        ├── Database/                  # from InfrastructureTests/Database (PostgresFixture)
        ├── Infrastructure/            # from the rest of InfrastructureTests (no container)
        └── Api/                       # from ApiTests (Endpoints/ holds EndpointsFixture)

.dockerignore                          # new: whitelist for API image builds
.github/workflows/conference-ci.yml    # new
.github/workflows/conference-migrate.yml  # new
.github/scripts/Write-TestSummary.ps1  # from the old repo
ARBCApps2.sln                          # + apps/conference solution folders and six projects
```

Documentation updated in the same PR, so the standards stay consistent (constitution
Governance):

- `ai-context/coding-standards.md`, Tests section (research R4): the `IntegrationTests` bullet
  lists `Database/`, `Infrastructure/` and `Api/` folders, and a new bullet explains why
  Docker-free infrastructure tests live in `Infrastructure/` (namespace
  `…IntegrationTests.Infrastructure`, no container fixture, because `UnitTests` doesn't
  reference Infrastructure) and that no `[SetUpFixture]` sits at the `…IntegrationTests` root.
- `apps/README.md`: Conference is no longer only "planned".
- `.github/workflows/README.md`: lists the two Conference workflows.
- `documentation/architecture.md`: migration step 2 is done, and Conference runs as a separate
  hub service until cutover.
- `CLAUDE.md`: "Project status" now/next.

**Structure Decision**: The standard hub app layout (`apps/README.md`, `coding-standards.md`),
filled with the old app's projects one-to-one, except tests (four projects become two, research
R4). Docker context is the repository root, so `shared/` can be added in step 3 without moving
the Dockerfile.

## Implementation order

Each phase leaves the branch building and its tests passing.

1. **Import**: `git archive` export → copy `lib/`, `api/`, `tests/` into the new layout; rename
   projects, namespaces and the DbContext; fix project references; add to the solution and the
   filter; build.
2. **Tests**: merge into `UnitTests` and `IntegrationTests` with the folders and fixture
   namespaces from R4; no `[SetUpFixture]` at the `Conference.IntegrationTests` root; add the
   fixture-namespace guard test; compare the test count with the baseline (plus the one guard
   test); all pass, and the `Infrastructure` tests start no container (except `R2ObjectStorageTests`, research R4).
3. **Addresses**: route prefix, hub paths, `appsettings.Development.json` origin, `.http` file,
   route and endpoint tests.
4. **Docker**: Dockerfile paths, root `.dockerignore`; build and smoke-run locally.
5. **CI**: `conference-ci.yml`, test summary script; verified on the PR, and with a docs-only PR
   after merge (quickstart step 5).
6. **Migrate**: `conference-migrate.yml`; verified only after the owner's hosted setup
   (quickstart steps 6 and 7).
7. **Docs**: `apps/conference/README.md` and the standards updates listed above.

Steps 6 to 10 of the quickstart (hosted setup, first migrate, walkthrough, isolation) happen
after merge, because the migrate tag must point at a commit on `main`.

## Complexity Tracking

| Violation | Why Needed | Simpler Alternative Rejected Because |
| --- | --- | --- |
| Conference issues its own HS256 tokens (constitution V: only `identity/` issues RS256 tokens) | `identity/` doesn't exist yet; extracting sign-in is migration step 4 with its own data plan | Building identity first would block the move on the largest step, and changing auth during a move breaks "move, not rewrite" |
| `Result`/`Error`, `ValidationBehavior` and the audit interceptor stay in Conference (constitution III: `Result` defined once in `shared/`) | Moving them is migration step 3, its own feature | Doing it here mixes a refactor into a move and makes the "same tests pass" check meaningless |
| Presentation pages pass through the API (hosting: files never pass through Render) | Existing behaviour of features 016 and 018; this feature changes no behaviour | Pre-signed R2 uploads and reads change the client contract; a later feature |
| The API deploys only from a `conference-migrate-*` tag (`hosting.md`: deploy when `apps/<app>/` or `shared/` changes) | Keeps the proven order: migrate, deploy that exact commit, confirm it is live. Only the team uses the service until cutover | A second deploy path for code-only changes could put code live before its migration. Revisit at cutover |
| Extra infrastructure: second Render service, Neon branch, R2 bucket (constitution VI) | The owner chose to leave the old setup untouched until cutover (spec clarification) | Reusing production's service, database or bucket was rejected in clarification. The extras are removed or promoted at cutover |
