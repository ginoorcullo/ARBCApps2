# Implementation Plan: One sign-in for the whole hub

**Branch**: `identity/plan` for this plan; one branch per pull request below | **Date**: 2027-01-01 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `identity/specs/001-identity-api/spec.md`

## Summary

Build the identity API from Conference's sign-in code, with one account per person and a role per app. It signs access tokens
with a private key (RS256). Conference and later apps check them with the public key, through one shared setup in `Shared.Api`.
A script that the owner runs copies Conference's accounts once. Conference then drops its own sign-in code but keeps its
tables. The work is split into five pull requests, and Conference switches over only when identity is running.

## Technical Context

**Language/Version**: C# on .NET 10 (SDK 10.0.100, `rollForward: latestFeature`), `Nullable` and `ImplicitUsings` enabled

**Primary Dependencies**: MediatR 12.5.0, FluentValidation 12.2.0, Npgsql.EntityFrameworkCore.PostgreSQL 10.0.3,
Microsoft.IdentityModel.JsonWebTokens 8.19.2, Microsoft.AspNetCore.Authentication.JwtBearer 10.0.15. All are already used by
Conference at these versions ([research.md](research.md) R17)

**Storage**: Neon PostgreSQL. A new database `identity` on the testing branch, with a limited role per service (R6)

**Testing**: NUnit 4. `Identity.UnitTests` (no Docker) and `Identity.IntegrationTests` (Testcontainers PostgreSQL). Token
checking is tested in `Shared.UnitTests`

**Target Platform**: Linux container on Render (chiseled ASP.NET 10 image); GitHub Actions `ubuntu-latest`

**Project Type**: Web service inside the hub monorepo, plus shared libraries and owner scripts (PowerShell)

**Performance Goals**: Sign-in under 2 seconds when awake and under 90 seconds after idle (SC-007). Checks on a pull request
finish within 15 minutes

**Constraints**: The repository is public: no secrets. The old service, its repository and production data are not touched.
Conference must work at every commit on `main`. The free host sleeps, so no timers. All free services share 750 hours a month

**Scale/Scope**: A few dozen accounts, 1 app now and about 5 later. 6 new projects, 15 endpoints in identity, 8 removed from
Conference, about 150 unit tests that move

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| Principle / rule | Status | Notes |
| --- | --- | --- |
| I. App independence | Pass | Neither service reads the other's data, and the database enforces it (R6). Conference gets names through identity's API (R9). The one-time copy is run by the owner, not by an app |
| II. Clean Architecture and CQRS | Pass | Identity has the usual four layers. Rules such as "the last hub admin stays" live in the domain |
| III. Explicit results, validated input | Pass | Same `Result`, validators and `ProblemDetails` from `shared/` |
| IV. Tested behavior | Pass | Conference's sign-in tests move along; new handlers, validators and endpoints get tests; the move's SQL is tested in CI |
| V. Secure by default | Pass | Settles the HS256 deviation recorded in Conference's move plan: only identity signs, apps hold a public key. Every anonymous address is listed in [contracts/http-api.md](contracts/http-api.md) |
| VI. Simplicity first | **Justified** | A new service, two database roles and one reusable workflow (Complexity Tracking). No new package |
| Platform: migrations | Pass | Applied by tag only. Conference's new migration changes nothing, so its previous version keeps working |
| Platform: hosting | Pass | Docker image, settings from the environment, `/health`, no timers |
| Workflow: branch, PR, plan approval | Pass | This is the written plan. Each pull request has its own `<area>/<short-name>` branch |
| Feature documentation | Pass | Spec, plan and tasks in `identity/specs/001-identity-api/`, linked by every pull request, also the Conference one |

**Post-design re-check (after Phase 1)**: unchanged. The design added the two database roles (needed for FR-037) and one change
to live connections (R10, needed for FR-021). Both are explained in the research.

## Project Structure

### Documentation (this feature)

```text
identity/specs/001-identity-api/
├── spec.md
├── plan.md                  # this file
├── research.md              # R1–R18: decisions and reasons
├── data-model.md            # tables, rules, state changes
├── quickstart.md            # validation, steps 1–9
├── contracts/
│   ├── access-token.md      # what identity writes and apps read
│   ├── http-api.md          # addresses, answers, error codes
│   ├── configuration.md     # settings per service
│   ├── account-move.md      # rules of the copy, and the steps for cutover
│   └── workflows.md         # CI, required checks, release tags
├── checklists/requirements.md
└── tasks.md                 # created by /speckit-tasks
```

### Source Code (repository root)

```text
identity/
├── README.md                        # rewritten: run, settings, release, moving accounts
├── identity.slnf                    # new: identity's six projects + the four shared libraries
├── Identity.Domain/                 # Accounts/ (User, UserAppRole, RefreshToken, PasswordResetCode, rules), Apps/ (App, AppRole)
├── Identity.Application/            # Auth/ (from Conference), Accounts/, Apps/, People/, Setup/ (first hub admin)
├── Identity.Infrastructure/         # Persistence/ + Migrations/, Security/ (token issuer, password hasher, reset code sender)
├── Identity.Api/                    # Controllers/, Commands/ (first-hub-admin, new-signing-key), Dockerfile
├── tests/
│   ├── Identity.UnitTests/
│   └── Identity.IntegrationTests/   # Database/ (incl. the move's SQL), Infrastructure/, Api/
└── tools/                           # New-SigningKey, Initialize-IdentityDatabase, Move-ConferenceAccounts (+ .sql),
                                     #   Add-FirstHubAdmin

shared/
├── Shared.Domain/                   # + HubClaims (claim names)
├── Shared.Infrastructure/           # + database retry settings (from Conference)
└── Shared.Api/                      # + AddHubAuthentication, HubTokenOptions + check, health check with commit (from Conference)

apps/conference/
├── Conference.Domain/               # Users/ removed; AccessId and AccessPermissions stay
├── Conference.Application/          # Auth/ removed; ISpeakerDirectory replaces IUserQueries
├── Conference.Infrastructure/       # user mapping and token issuer removed; Identity/ (HTTP client); StopUsingUserTables migration
├── Conference.Api/                  # AuthController and seed-admin removed; uses AddHubAuthentication
└── tools/Test-Walkthrough.ps1       # signs in through identity

.github/
├── scripts/detect-changes.sh        # new
└── workflows/                       # identity-ci, identity-migrate, release-api (new); conference-migrate shortened

ARBCApps2.sln, .dockerignore         # + identity's projects
```

**Structure Decision**: identity follows the same layers and names as every app. Its folder sits next to `apps/`, because it is
the one service all apps depend on.

## Implementation order

Each pull request leaves `main` working and can be reviewed alone. Conference keeps its own sign-in until number 4.

| # | Branch | Contents | Stories |
| --- | --- | --- | --- |
| 1 | `shared/hub-tokens` | `HubClaims`, `AddHubAuthentication` and its settings check, retry settings and health check moved, detection script for CI. Conference uses the two moved pieces and is otherwise unchanged | Base for US1, US2 |
| 2 | `identity/sign-in` | The six projects, first migration, sign-in, renewal, sign-out, `/me`, passwords, clean-up of old sessions, first hub admin, container, Identity CI | US1, US5, US6-1, US6-2 |
| 3 | `identity/accounts` | Accounts, roles, turning off and on, reset codes by a hub admin, apps, people in an app. The move script and its tests, the setup scripts, the reusable release workflow | US3, US4, US6-3 |
| – | Owner | Quickstart steps 6 and 7: hosting, release of identity, account move, first hub admin | US4, US6 |
| 4 | `conference/hub-sign-in` | Conference accepts only hub tokens, gets speaker names from identity, closes live connections with the token, loses its sign-in code. Walkthrough script and docs | US2 |
| – | Owner | Quickstart steps 8 and 9: release of Conference, walkthrough, limited database role, final checks | US2, US6-4 |
| 5 | `docs/step-4-done` | Tick the to-do list, mark step 4 done, add later work (drop Conference's user tables) | |

Documentation that changes with the code: `ai-context/coding-standards.md` (authentication, shared libraries),
`ai-context/hosting.md` (identity's database, a limited role per service), `shared/README.md`, `.github/workflows/README.md`,
`CLAUDE.md` and both service READMEs.

## Risks

| Risk | How it is caught or limited |
| --- | --- |
| EF Core's generated migration drops Conference's user tables | It is emptied by hand (R8). A test checks that it has no operations, and quickstart step 5 compares the scripts |
| The test tokens in Conference's tests differ from identity's real ones | Both use `HubClaims`; the walkthrough uses the real pair |
| Changing `conference-migrate.yml` breaks a release that works today | Its settings are checked before anything touches the database. It is first used for Conference in step 8, after identity's release has proven the shared part |
| Changing the detection step skips a required check | The script has tests, and pull request 1 itself touches `shared/`, so all jobs must run on it |
| Conference trusts a wrong or old key | Startup check on the setting, and the walkthrough right after the release |
| `conference_app` misses a right that Conference needs | It is switched on only after a passing walkthrough, which then runs again (step 8) |
| The free hours run out with a third service | Services sleep when unused, and nothing pings them. Check the usage on Render a week after the release |

## Complexity Tracking

| Violation | Why Needed | Simpler Alternative Rejected Because |
| --- | --- | --- |
| A new service with four projects and two test projects (constitution VI) | One login for several apps needs one place that signs tokens (constitution V). The layers are required for every API (constitution II) | Leaving sign-in in Conference would make every app depend on Conference |
| Two limited database roles | FR-037: neither service may read the other's data, and Neon's console roles can read everything | One shared role is what exists today, and a leak of either service would expose both databases, with every password hash |
| A reusable release workflow | Two services need the same 300 lines of release steps | A copy per service means every fix has to be made twice, and once more per later app |
