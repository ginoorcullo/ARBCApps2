# Implementation Plan: Common libraries for every hub API

**Branch**: `shared/common-libraries` | **Date**: 2026-12-29 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `shared/specs/001-common-libraries/spec.md`

## Summary

Move the code every API needs out of Conference into four shared projects, one per layer: `Shared.Domain`,
`Shared.Application`, `Shared.Infrastructure` and `Shared.Api`. Conference references them and keeps no copy. Behavior stays
the same: same responses, settings and database schema, and no new packages. The one design change is a small interface,
`IAuditUser`, so the audit step no longer knows Conference's access levels. A new `Shared CI` workflow runs the shared tests,
and the feature ends with a release to Conference's testing service.

## Technical Context

**Language/Version**: C# on .NET 10 (SDK 10.0.100, `rollForward: latestFeature`), `Nullable` and `ImplicitUsings` enabled

**Primary Dependencies**: MediatR 12.5.0, FluentValidation 12.2.0, Npgsql.EntityFrameworkCore.PostgreSQL 10.0.3 and the
ASP.NET Core shared framework. All are already used by Conference at these versions

**Storage**: Neon PostgreSQL, unchanged. No migration ([research.md](research.md) R6)

**Testing**: NUnit 4. New `Shared.UnitTests` (no Docker); Conference's two test projects stay, with Testcontainers PostgreSQL
for database tests

**Target Platform**: Linux container on Render (chiseled ASP.NET 10 image); GitHub Actions `ubuntu-latest`

**Project Type**: Class libraries inside the hub monorepo, used by web services

**Performance Goals**: No change at run time. All checks on a PR finish within 15 minutes (SC-005)

**Constraints**: No change in behavior, settings, schema or packages. `Shared.Domain` has no dependencies. Shared code never
references an app. The required checks on `main` keep working throughout. The repository is public: no secrets

**Scale/Scope**: 14 source files move, and about 150 files change, most by one `using` line. 1,046 existing tests, of which
45 move. 5 new projects, 1 new workflow

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle / rule | Status | Notes |
| --- | --- | --- |
| I. App independence | Pass | Shared projects reference no app and hold no app-specific rules. The change outside Conference's folder is a deliberate move into `shared/` |
| II. Clean Architecture and CQRS | Pass | One shared project per layer, so Domain gets no packages and EF Core stays in Infrastructure (R1) |
| III. Explicit results, validated input | Pass | Settles the deviation recorded in Conference's move plan: `Result` and `ValidationBehavior` are now defined once in `shared/` |
| IV. Tested behavior | Pass | All 1,046 tests stay and keep their assertions; pieces without direct tests get them (R7); database tests use Testcontainers only |
| V. Secure by default | Pass | The encryption check and the CORS allow-list check move unchanged, and messages still never show the connection string. Conference's own HS256 tokens stay until step 4, a deviation already recorded in its move plan |
| VI. Simplicity first | **Justified** | Four libraries and a test project are new (Complexity Tracking). No new package, service or infrastructure |
| Platform: migrations | Pass | None added; CI checks that the model has no pending change |
| Platform: hosting | Pass | Same Docker image and settings. Conference still deploys only from its tag, a deviation already recorded in its move plan |
| Workflow: branch, PR, plan approval | Pass | `shared/common-libraries`; this is the written plan a large change needs |
| Feature documentation | Pass | Spec, plan and tasks in `shared/specs/001-common-libraries/` |

**Post-design re-check (after Phase 1)**: unchanged. The contracts add one interface (`IAuditUser`) and two registration
methods, which hold lines Conference already has. No endpoint, setting, schema or package is added.

## Project Structure

### Documentation (this feature)

```text
shared/specs/001-common-libraries/
├── spec.md
├── plan.md                    # this file
├── research.md                # R1–R11: decisions and reasons
├── data-model.md              # audit details, system identity, outcome types (nothing stored changes)
├── quickstart.md              # validation run, steps 1–8, with the test baseline
├── contracts/
│   ├── shared-libraries.md    # public types per project, and which layer may use them
│   └── workflows.md           # Shared CI job names, required checks
├── checklists/requirements.md
└── tasks.md                   # created by /speckit-tasks
```

### Source Code (repository root)

```text
shared/
├── README.md                          # rewritten: what each project offers, who may use it, what doesn't belong
├── shared.slnf                        # new: the five shared projects
├── Shared.Domain/                     # Result, Error, ErrorType, AuditableEntity, SystemIdentity
├── Shared.Application/                # ValidationBehavior, IAuditUser (new)
├── Shared.Infrastructure/             # AuditInterceptor, AuditConfigurationExtensions, DatabaseOptions + validator,
│                                      #   AddDatabaseOptions
├── Shared.Api/                        # ResultExtensions, ListenPort, ForwardedHeadersSetup, UiCorsOptions + validator,
│                                      #   AddUiCorsOptions
└── tests/
    └── Shared.UnitTests/              # Domain/, Application/, Infrastructure/, Api/ folders; no Docker

apps/conference/
├── conference.slnf                    # + the four shared libraries
├── Conference.Domain/                 # Common/ removed; references Shared.Domain
├── Conference.Application/            # Behaviors/ removed; ICurrentUser extends IAuditUser; references Shared.Application
├── Conference.Infrastructure/         # audit and DatabaseOptions files removed; references Shared.Infrastructure
├── Conference.Api/                    # Cors/, Hosting/, ResultExtensions, ForwardedHeadersSetup removed;
│   └── Dockerfile                     #   references Shared.Api; copies the shared projects
└── tests/                             # 45 tests move out; one-line `using` changes elsewhere

ARBCApps2.sln                          # + shared solution folder and five projects
.dockerignore                          # + the four shared library folders
.github/workflows/shared-ci.yml        # new
```

Documentation updated in the same PR, so the standards stay consistent (constitution Governance):

- `ai-context/coding-standards.md`: names the four shared projects and which layer uses which; adds `shared/shared.slnf`;
  says that `Shared.UnitTests` may reference all four, since none of its tests need Docker.
- `CLAUDE.md`: project status, the shared libraries line and the solution filter rule.
- `.github/workflows/README.md`: Shared CI and the new required checks.
- `apps/conference/README.md`: until cutover, a fix copied from the old repository goes to `shared/` if its code moved.
- `documentation/todo.md` and `documentation/architecture.md`: step 3's code is done. The release items are ticked after the
  release, in a small follow-up PR.

**Structure Decision**: one shared project per Clean Architecture layer, with a single Docker-free test project. The names
mirror the layers of every app, so a developer who knows one app knows where to look (R1, R2, R7).

## Implementation order

Each step leaves the solution building and all tests passing, and ends with a commit. Existing tests move with their code.

1. **Shared.Domain**: first create the five empty projects, `shared.slnf` and the solution folder. Then move the five
   `Domain/Common` types and their tests, and switch Conference over. This has the widest
   diff, almost all of it one-line `using` changes.
2. **Shared.Application**: move `ValidationBehavior` and its tests. Add `IAuditUser` and let `ICurrentUser` extend it.
3. **Shared.Infrastructure**: move the audit and database setting code. Add `AddDatabaseOptions` and register `IAuditUser`.
   Check that the migration script is unchanged.
4. **Shared.Api**: move the error mapping, port, forwarded headers and CORS settings. Add `AddUiCorsOptions`.
5. **Container and CI**: `Dockerfile`, `.dockerignore` and `shared-ci.yml`. Build and start the image locally. From step 1
   until here the image doesn't build, which only matters on the branch.
6. **New tests**: cover what was tested only through Conference so far, and rewrite `shared/README.md`.
7. **Docs and validation**: the updates listed above, quickstart steps 1 to 5, then the PR.
8. **After the merge**: required checks (owner), release tag, role walkthrough, follow-up docs PR (quickstart steps 6 to 8).

## Risks

| Risk | How it is caught |
| --- | --- |
| The move changes the database model | Tried in advance with no change (R6). CI's pending-change check and the script comparison repeat it |
| A piece moves but its startup check is no longer registered | Conference's existing startup tests, plus new tests of both registration methods |
| `AuditInterceptor` can't be created because `IAuditUser` isn't registered | Conference's registration and database tests create it the way the API does |
| The image misses a shared project | The required `Conference – API container` check builds and starts it |
| A changed assertion hides in a large diff | One commit per project, and the review step in quickstart step 2 |

## Complexity Tracking

| Violation | Why Needed | Simpler Alternative Rejected Because |
| --- | --- | --- |
| Four new library projects instead of extending one (constitution VI) | Each layer may only get its own dependencies: Domain none, Application no EF Core (constitution II, FR-009) | A single library would pass EF Core, MediatR and ASP.NET Core on to every Domain project. Two libraries would give Application EF Core |
| A new test project and workflow for `shared/` | Shared code needs tests that run without any app, once per PR (FR-012, FR-013) | Keeping them in Conference would tie identity to Conference's tests and repeat them for every API |
