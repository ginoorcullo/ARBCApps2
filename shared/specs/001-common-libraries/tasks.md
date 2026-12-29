# Tasks: Common libraries for every hub API

**Input**: Design documents from `shared/specs/001-common-libraries/`

**Prerequisites**: [plan.md](plan.md), [spec.md](spec.md), [research.md](research.md), [data-model.md](data-model.md),
[contracts/](contracts/), [quickstart.md](quickstart.md)

**Tests**: included, because the spec asks for them (FR-011, FR-012). Moved tests move with their code in Story 1; new tests
are in Story 3.

**Organization**: by user story. Each group ends with a commit that builds and passes its tests.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: can run in parallel (different files, no dependency on an unfinished task)
- **[Story]**: US1, US2 or US3 from the spec
- **OWNER**: only the repository owner can do it, or it needs the owner's go-ahead at that moment
- `CONF` = `apps/conference`, `UT` = `CONF/tests/Conference.UnitTests`, `IT` = `CONF/tests/Conference.IntegrationTests`,
  `ST` = `shared/tests/Shared.UnitTests`

**Rules for every move**: use `git mv`, so the history follows the file. Change only the namespace, the `using` lines and
what the task names. Keep each file's encoding. Rewrite comments that point to the old repository ("FR-024", "feature 007,
research R6") so they explain themselves (research R5). Never change an assertion in a moved test.

---

## Phase 1: Setup

**Purpose**: a baseline to compare with

- [X] T001 Merge the package fix (`conference/fix-cryptography-package`) into `main` first. Run `git fetch` and merge `origin/main` into this branch. If it holds anything besides that fix since `3bd5693`, measure the test counts in quickstart.md again. Before any code changes, write the new commit and `main`'s build warnings (expect none) into quickstart.md's baseline, and write the baseline migration script to `$env:TEMP\before.sql` with the command from quickstart step 3

---

## Phase 2: Foundational (blocks every story)

**Purpose**: the five empty projects, known to the solution and the filters

- [X] T002 [P] Create `shared/Shared.Domain/Shared.Domain.csproj`: `Microsoft.NET.Sdk`, `net10.0`, `ImplicitUsings` and `Nullable` enabled, no package, framework or project reference
- [X] T003 [P] Create `shared/Shared.Application/Shared.Application.csproj`: same properties; packages MediatR 12.5.0 and FluentValidation 12.2.0; references `Shared.Domain`
- [X] T004 [P] Create `shared/Shared.Infrastructure/Shared.Infrastructure.csproj`: same properties; package Npgsql.EntityFrameworkCore.PostgreSQL 10.0.3; `FrameworkReference` to `Microsoft.AspNetCore.App` with the same explaining comment as `CONF/Conference.Infrastructure/Conference.Infrastructure.csproj`; references `Shared.Application`
- [X] T005 [P] Create `shared/Shared.Api/Shared.Api.csproj`: `Microsoft.NET.Sdk` (not the Web SDK), same properties; `FrameworkReference` to `Microsoft.AspNetCore.App`; references `Shared.Domain`
- [X] T006 Create `ST/Shared.UnitTests.csproj` with the same properties, packages, versions and NUnit `Using` as `UT/Conference.UnitTests.csproj`; references all four shared projects
- [X] T007 Add the projects to `ARBCApps2.sln`: the four libraries in solution folder `shared`, the test project in `shared/tests` (`dotnet sln add --solution-folder`). Check that the diff only adds lines
- [X] T008 Create `shared/shared.slnf` (path `..\\ARBCApps2.sln`, all five shared projects) and add the four libraries, not the test project, to `CONF/conference.slnf`
- [X] T009 Build `shared/shared.slnf` and `CONF/conference.slnf`; commit "build(shared): add the shared projects"

**Checkpoint**: both filters build, and nothing has moved yet

---

## Phase 3: User Story 1 - Conference runs on the shared code with no visible difference (Priority: P1) 🎯 MVP

**Goal**: every common piece lives once, in `shared/`, and Conference uses it from there.

**Independent Test**: quickstart steps 2, 3 and 5: all existing tests pass with unchanged assertions, the migration script is
identical, and no copy is left in Conference.

### Shared.Domain

- [ ] T010 [US1] Move `Result.cs`, `Error.cs`, `ErrorType.cs`, `AuditableEntity.cs` and `SystemIdentity.cs` from `CONF/Conference.Domain/Common/` to `shared/Shared.Domain/`, namespace `Shared.Domain`. The system identity keeps the value `00000000-0000-0000-0000-000000000001`; its comment names seed data and work done without a signed-in user, not Conference's guests. The example code in `Error.cs` becomes a neutral one, `Item.NameRequired`
- [ ] T011 [US1] Reference `Shared.Domain` from `CONF/Conference.Domain/Conference.Domain.csproj`. In the 146 files that have it, replace `using Conference.Domain.Common;` with `using Shared.Domain;` in its alphabetical place. No other change in those files
- [ ] T012 [US1] Move `ErrorTests.cs` and `ResultTests.cs` from `UT/Domain/Common/` to `ST/Domain/`, namespace `Shared.UnitTests.Domain`
- [ ] T013 [US1] Build `CONF/conference.slnf`; run `ST` (expect 8) and `UT` (expect 410); run `dotnet ef migrations has-pending-model-changes` (expect no changes); commit "refactor(shared): move the result and audit types to Shared.Domain"

### Shared.Application

- [ ] T014 [US1] Move `ValidationBehavior.cs` from `CONF/Conference.Application/Behaviors/` to `shared/Shared.Application/`, namespace `Shared.Application`. Its comment about our own error codes keeps the form `Area.Name` and drops the Conference example
- [ ] T015 [P] [US1] Create `shared/Shared.Application/IAuditUser.cs`: `Guid UserId { get; }`, documented as "the signed-in user's ID, or `SystemIdentity.Id` when nobody is signed in"
- [ ] T016 [US1] Reference `Shared.Application` from `CONF/Conference.Application/Conference.Application.csproj` (its own packages stay). In `CONF/Conference.Application/Abstractions/ICurrentUser.cs`, extend `IAuditUser` and drop the interface's own `UserId`; `IsAuthenticated`, `SessionId` and `AccessLevel` stay. Update the `using` in `CONF/Conference.Application/DependencyInjection.cs`
- [ ] T017 [US1] Move `UT/Application/Behaviors/ValidationBehaviorTests.cs` to `ST/Application/`, namespace `Shared.UnitTests.Application`. Update the `using` in the seven other tests that use the behavior: under `UT/Application/`, `Auth/SignupCommandValidatorTests.cs`, `Display/DisplayHandlerTests.cs`, `Presentations/ScreenHandlerTests.cs`, `Presentations/UploadHandlerTests.cs`, `Questions/ListQuestionsQueryValidatorTests.cs`, `Questions/QueueOrderHandlerTests.cs` and `Questions/SubmitQuestionCommandValidatorTests.cs`
- [ ] T018 [US1] Build `CONF/conference.slnf`; run `ST` (expect 13) and `UT` (expect 405); commit "refactor(shared): move the validation behavior to Shared.Application"

### Shared.Infrastructure

- [ ] T019 [US1] Move `AuditInterceptor.cs` and `DatabaseOptions.cs` from `CONF/Conference.Infrastructure/Persistence/`, and `AuditConfigurationExtensions.cs` from its `Configurations/` folder, to `shared/Shared.Infrastructure/`, namespace `Shared.Infrastructure`. The interceptor takes `IAuditUser` instead of `ICurrentUser`. `AuditConfigurationExtensions` becomes `public` with complete XML docs. The three database messages keep their exact wording
- [ ] T020 [US1] Create `shared/Shared.Infrastructure/DatabaseOptionsExtensions.cs` with `AddDatabaseOptions(this IServiceCollection, IConfiguration)`: the lines from `AddInfrastructure` that read `ConnectionStrings:Default`, register the validator and call `ValidateOnStart`, with their comment
- [ ] T021 [US1] Reference `Shared.Infrastructure` from `CONF/Conference.Infrastructure/Conference.Infrastructure.csproj`. In `CONF/Conference.Infrastructure/DependencyInjection.cs`, call `AddDatabaseOptions(configuration)` and register `IAuditUser` as scoped, resolving to the registered `ICurrentUser`, next to `AuditInterceptor`. Add the `using` to the configurations that call `ConfigureAudit()`, to `CONF/Conference.Api/DesignTimeDbContextFactory.cs`, and to the tests that name the moved types: those under `IT/Database/`, and `IT/Api/Endpoints/EndpointsApiFactory.cs`
- [ ] T022 [US1] Move `IT/Infrastructure/DatabaseOptionsTests.cs` to `ST/Infrastructure/`, namespace `Shared.UnitTests.Infrastructure`
- [ ] T023 [US1] Build `CONF/conference.slnf`; run `ST` (expect 25), `UT` (expect 405) and `IT` with Docker (expect 616); check for pending model changes; write `$env:TEMP\after.sql` and compare it with `before.sql` (expect no difference; if there is one, stop and report); commit "refactor(shared): move the audit and database setting code to Shared.Infrastructure"

### Shared.Api

- [ ] T024 [US1] Move `ResultExtensions.cs` (from `CONF/Conference.Api/Http/`), `ListenPort.cs` (from `Hosting/`), `ForwardedHeadersSetup.cs` (from `RateLimiting/`), `UiCorsOptions.cs` and `UiCorsOptionsValidator.cs` (from `Cors/`) to `shared/Shared.Api/`, namespace `Shared.Api`. Add the `using` lines the Web SDK used to supply. In the validator's message and the options' comment, the example address becomes `https://app.example.com`. In `ForwardedHeadersSetup.cs`, the comments say "client" instead of "guest". Keep the measured description of Render's proxy headers
- [ ] T025 [US1] Create `shared/Shared.Api/UiCorsOptionsExtensions.cs` with `AddUiCorsOptions(this IServiceCollection, IConfiguration)`: the lines from `CONF/Conference.Api/Program.cs` that bind `Cors`, register the validator and call `ValidateOnStart`
- [ ] T026 [US1] Reference `Shared.Api` from `CONF/Conference.Api/Conference.Api.csproj`. In `Program.cs`, call `AddUiCorsOptions(builder.Configuration)`; the CORS policy with its methods and guest ID header stays there. Update the `using` lines in the four controllers, `RateLimiting/QuestionSubmitLimiter.cs`, `Hubs/HubOriginCheck.cs`, `IT/Api/Endpoints/PresentationUploadLimitTests.cs` and `IT/Api/RateLimiting/QuestionSubmitLimitTests.cs`
- [ ] T027 [US1] Move `IT/Api/Hosting/ListenPortTests.cs` to `ST/Api/`, and `ToProblem_MapsTypeToStatusAndCarriesCode` and `ToProblem_WithFieldErrors_ListsEveryField` from `IT/Api/Http/ResultExtensionsTests.cs` to `ST/Api/ResultExtensionsTests.cs`, namespace `Shared.UnitTests.Api`. `ToProblem_StorageUnavailable_Is503WithItsCode` stays in Conference, because it checks a Conference error; in its file, `using Shared.Api;` replaces `using Conference.Api.Http;`
- [ ] T028 [US1] Run everything: `ST` (expect 45), `UT` (expect 405), `IT` (expect 596), 1,046 in total; pending model changes; script comparison; the first two searches in quickstart step 5 (expect no match). Build warnings must be the same as in quickstart.md's baseline. Commit "refactor(shared): move the API building blocks to Shared.Api"

**Checkpoint**: Story 1 is complete. Conference behaves the same and holds no copy. The container image doesn't build until
Phase 4

---

## Phase 4: User Story 2 - Changes to shared code are checked and released safely (Priority: P2)

**Goal**: the image builds with the shared projects, and every PR that touches `shared/` runs the shared tests.

**Independent Test**: quickstart step 4 now, and steps 6 to 8 after the merge (Phase 7).

- [ ] T029 [P] [US2] Update `CONF/Conference.Api/Dockerfile`: copy the four shared `.csproj` files before the restore and the four shared folders before the publish; correct the comment that says "and later shared/", and the one that points to `Hosting/ListenPort.cs` (now `shared/Shared.Api/ListenPort.cs`). Still no `ARG`
- [ ] T030 [P] [US2] Update `.dockerignore`: let in `shared/Shared.Domain/`, `shared/Shared.Application/`, `shared/Shared.Infrastructure/` and `shared/Shared.Api/` by name, never `shared/` as a whole; update the comment about step 3
- [ ] T031 [US2] Build the image and check it the way the `api-container` job in `.github/workflows/conference-ci.yml` does: non-root user, `/health` answers 200 with the same placeholder settings and `PORT=10000`, `/swagger/index.html` answers 404. Remove the container afterwards
- [ ] T032 [P] [US2] Create `.github/workflows/shared-ci.yml` exactly as [contracts/workflows.md](contracts/workflows.md) says: jobs `Shared – detect changes` and `Shared – build and test`, `contents: read`, no secrets, no `paths` filter, same concurrency rules as Conference CI, artifact `shared-test-results`. Run its path check locally with four file lists: `shared/README.md` and `global.json` count as changed; `apps/conference/README.md` and `documentation/todo.md` don't
- [ ] T033 [P] [US2] Update `.github/workflows/README.md`: add `shared-ci.yml` to the table, and the two `Shared –` jobs to the required checks, noting that the owner adds them after the merge
- [ ] T034 [US2] Commit "ci(shared): add Shared CI and copy the shared projects into the Conference image"

**Checkpoint**: the image builds, starts and answers `/health`

---

## Phase 5: User Story 3 - The next API starts from the shared code (Priority: P3)

**Goal**: every shared piece is proven to work without Conference, and a new developer can tell what is there.

**Independent Test**: quickstart step 1: `dotnet test shared/shared.slnf` passes without Docker and builds no Conference
project.

These tests describe code that already exists, so they pass at once. T040 checks that they can fail.

- [ ] T035 [P] [US3] Create `ST/Domain/DependencyTests.cs`: the `Shared.Domain` assembly references only the .NET runtime (`System.*`) (FR-009). Create `ST/Domain/SystemIdentityTests.cs`: `SystemIdentity.Id` is `00000000-0000-0000-0000-000000000001`, because existing rows use it
- [ ] T036 [P] [US3] Create `ST/Infrastructure/AuditInterceptorTests.cs`, without a database (research R7): a small test entity and context on the PostgreSQL provider with an address that is never contacted, plus an interceptor that ends the save with `SuppressWithResult`. The test user implements only `IAuditUser`. Cases: an insert sets all four values; an update sets only the updated pair; code that changes a created value doesn't get it saved; `SystemIdentity.Id` is recorded when nobody is signed in; `SaveChanges` and `SaveChangesAsync` both do it; `ConfigureAudit` makes the four columns required
- [ ] T037 [P] [US3] Create `ST/Api/UiCorsOptionsValidatorTests.cs`: a wildcard, a path, a trailing slash, a query, another scheme and plain text are refused, and the message names `Cors:AllowedOrigins` and the entry; `http` is accepted only in Development; an empty list is refused outside Development; several bad entries are all reported; no message contains "askus"
- [ ] T038 [P] [US3] Create `ST/Api/ForwardedHeadersSetupTests.cs`, running ASP.NET Core's forwarded headers middleware on a test request: the client address comes from `CF-Connecting-IP`; `X-Forwarded-For` is ignored; the scheme comes from `X-Forwarded-Proto`; without the header, the connection's own address stays
- [ ] T039 [P] [US3] Create `ST/Infrastructure/DatabaseOptionsExtensionsTests.cs` and `ST/Api/UiCorsOptionsExtensionsTests.cs`: each registration method reads its setting (`ConnectionStrings:Default`, `Cors:AllowedOrigins`), and a bad value fails the host's startup validation (`IStartupValidator`). The database message never contains the password
- [ ] T040 [US3] For each new test file, break the line it guards, see the test fail, and restore the line. Then run `dotnet test shared/shared.slnf`, note the number of new tests in quickstart.md, and check that `git diff` shows no change in the library code
- [ ] T041 [P] [US3] Rewrite `shared/README.md`: the four projects, what each offers and which layer may use it (from [contracts/shared-libraries.md](contracts/shared-libraries.md)); what an API must register itself; what doesn't belong here; how to run the tests; that JWT validation comes with step 4
- [ ] T042 [US3] Commit "test(shared): test every shared piece without Conference"

**Checkpoint**: all three stories work on the branch

---

## Phase 6: Polish, validation and the pull request

- [ ] T043 [P] Update `ai-context/coding-standards.md`: which layer references which shared project (Architecture); `shared/shared.slnf` (Solution filters); that `Shared.UnitTests` may reference all four shared projects because none of its tests need Docker (Tests)
- [ ] T044 [P] Update `CLAUDE.md`: project status (step 3's code is in `shared/`; next is identity), the shared libraries line (project names; JWT validation comes with step 4), and `shared/shared.slnf` in the solution filter rule
- [ ] T045 [P] Update `CONF/README.md`: until cutover, a fix copied from the old repository goes to `shared/` when its code has moved there
- [ ] T046 [P] Update `README.md` (Status), `documentation/architecture.md` (migration step 3, with a link to this spec) and `documentation/todo.md` (tick step 3's finished items; the release item stays open)
- [ ] T047 Run quickstart steps 1 to 5 from a clean build. Check the full diff for secrets and for changed assertions (`git diff main -M`). Go through every match of the app wording search in quickstart step 5 (FR-008), and confirm its last check: same packages as `main`, and no `appsettings` change (FR-010, SC-007)
- [ ] T048 Commit the docs. OWNER: approve the push and the PR to `main`, which links this spec folder. On the PR, both `Shared –` checks and all `Conference –` checks run and pass within 15 minutes (SC-005)

---

## Phase 7: User Story 2, after the merge

**Purpose**: the parts of Story 2 that need the code on `main`

- [ ] T049 [US2] OWNER: merge the PR, then add `Shared – detect changes` and `Shared – build and test` to the required checks in the "Protect main" ruleset (quickstart step 6)
- [ ] T050 [US2] OWNER: approve the release tag `conference-migrate-<date>` on the merge commit (quickstart step 7). Expect: 0 migrations applied, and `/health` reports that commit
- [ ] T051 [US2] OWNER: run `CONF/tools/Test-Walkthrough.ps1` against the testing service (quickstart step 8). Expect `0 failed`. If anything fails, tag the previous `main` commit and report
- [ ] T052 [US2] Open a follow-up PR that changes only `documentation/todo.md` and `documentation/architecture.md` (step 3 done, with the release date) and `.github/workflows/README.md` (remove the note that the owner still has to add the `Shared –` checks). Check that the shared and Conference test jobs are skipped. Then add a commit that ticks T049 to T052 in `shared/specs/001-common-libraries/tasks.md`, and check that both sets of jobs now run and pass: this is a change under `shared/` with none in Conference

---

## Dependencies & Execution Order

```text
Phase 1 → Phase 2 → Phase 3 (US1) → Phase 4 (US2) ─┐
                                  → Phase 5 (US3) ─┴→ Phase 6 → merge → Phase 7 (US2)
```

- **US1** needs only the empty projects. Its four groups run in order, because each shared project builds on the one before:
  Domain → Application → Infrastructure. `Shared.Api` only needs Domain, but shares Conference files with the others.
- **US2** (Phase 4) and **US3** (Phase 5) both need US1 and don't depend on each other.
- **Phase 7** needs the merge, because releases run only for commits on `main`.

### Parallel opportunities

- **Phase 2**: T002 to T005, four separate project files.
- **US1**: only T015. The moves touch the same Conference files, so they run one after another.
- **US2**: T029, T030, T032 and T033. T031 waits for T029 and T030.
- **US3**: T035 to T039 and T041, all in separate files.
- **Phase 6**: T043 to T046, separate documents.

### Example: User Story 3

```text
Together:  T035 DependencyTests | T036 AuditInterceptorTests | T037 UiCorsOptionsValidatorTests
           T038 ForwardedHeadersSetupTests | T039 registration tests | T041 shared/README.md
Then:      T040 prove that the tests can fail → T042 commit
```

---

## Implementation Strategy

**MVP**: Phases 1 to 3. After T028 the code has moved and Conference is proven unchanged. It isn't ready to merge yet: the
image doesn't build until Phase 4, and the required `Conference – API container` check would block it.

**One PR** with all of Phases 1 to 6 (research R10), reviewed commit by commit: the four `refactor(shared)` commits hold the
mechanical changes, and everything else is small.

**Stop and report** if the migration script differs (T023, T028), if a test count doesn't match, or if a moved test only
passes with a changed assertion. Each of those means that behavior changed.
