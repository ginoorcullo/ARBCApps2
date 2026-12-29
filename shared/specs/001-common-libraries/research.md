# Research: Common libraries for every hub API

**Feature**: [spec.md](spec.md) | **Date**: 2026-12-29

Each entry gives the decision, the reason and what else was considered.

## R1. Four projects, one per layer

**Decision**: `Shared.Domain`, `Shared.Application`, `Shared.Infrastructure` and `Shared.Api` in `shared/`. Each layer of an
API references the shared project of the same layer.

| Project | References | Packages (same versions as Conference) |
| --- | --- | --- |
| `Shared.Domain` | none | none |
| `Shared.Application` | `Shared.Domain` | MediatR 12.5.0, FluentValidation 12.2.0 |
| `Shared.Infrastructure` | `Shared.Application` | Npgsql.EntityFrameworkCore.PostgreSQL 10.0.3, plus the ASP.NET Core shared framework for options and configuration, as in `Conference.Infrastructure` |
| `Shared.Api` | `Shared.Domain` | none; the ASP.NET Core shared framework only |

**Rationale**: a project's packages flow to everything that references it. With one library, `Conference.Domain` would get
EF Core, MediatR and ASP.NET Core just to use `Result`, which the constitution forbids (II) and FR-009 rules out. The names
match the layers, so it is obvious which one a layer may use.

**Alternatives considered**: one `Shared` project (breaks the layer rule); two projects, "Domain" and "everything else"
(`Application` would get EF Core); one project per piece (seven or more small projects for no gain).

## R2. Flat namespaces that match the project names

**Decision**: every type sits directly in its project's namespace, for example `Shared.Domain.Result`. No sub-namespaces.

**Rationale**: `using Conference.Domain.Common;` becomes `using Shared.Domain;` one for one, so about 130 of the changed
files differ by a single line and are quick to review. Each project holds a handful of files, and folders would only add
names to remember.

**Alternatives considered**: `Shared.Domain.Results` and `Shared.Domain.Auditing` (two `using` lines in many files); a
`Hub.` prefix (longer, and nothing else in the repo is called `Shared`).

## R3. The audit step asks for `IAuditUser`, not Conference's `ICurrentUser`

**Decision**: `Shared.Application` gets `IAuditUser` with one member, `Guid UserId`. `AuditInterceptor` takes that.
Conference's `ICurrentUser` extends it and keeps its session and access level. `AddInfrastructure` registers `IAuditUser` as
the same instance as `ICurrentUser`.

**Rationale**: the step only reads the user ID, while `ICurrentUser` exposes Conference's `AccessId`, which shared code may
not know (FR-007, FR-008). Because `ICurrentUser` extends the new interface, the handlers and test
doubles that use it work as they are. Registering `IAuditUser` in `AddInfrastructure`, next to the interceptor, means
`Program.cs` and the existing registration tests need no change for it.

When nobody is signed in, `UserId` is `SystemIdentity.Id`, as today. The interface's documentation makes that part of its
contract.

**Alternatives considered**: a shared `ICurrentUser` and a renamed Conference one (changes every handler that uses it); a
generic `ICurrentUser<TAccess>` (the interceptor would need the type parameter too); passing a `Func<Guid>` (hard to read in
registrations).

## R4. Startup checks move together with their registration

**Decision**: `Shared.Infrastructure` offers `AddDatabaseOptions(configuration)` and `Shared.Api` offers
`AddUiCorsOptions(configuration)`. Each holds the lines Conference has today: bind the setting, register the validator, check
it at startup.

**Rationale**: a check only stops a bad start if `ValidateOnStart` is registered too. If only the classes moved, a new API
could forget that line, and a bad setting would show up at the first request instead. This moves existing lines; the
setting names stay `ConnectionStrings:Default` and `Cors:AllowedOrigins`.

**What stays in Conference**: the database context and its retry settings, and the CORS policy itself (allowed methods and
headers), because it names Conference's guest ID header.

**Alternatives considered**: moving only the classes (easy to misuse); one `AddSharedDefaults()` that registers everything
(hides what an API gets, and not every API needs all of it).

## R5. One neutral example in a startup message

**Decision**: the message for a malformed allowed origin shows `https://app.example.com` instead of Conference's address.

**Rationale**: FR-008. It is the only app-specific text in a message. No test checks it, and it appears only in the startup
log, never in a response.

**Comments**: comments that point to old-repository features ("feature 007, research R6") are rewritten to explain themselves,
as the spec's assumptions say. Comments that name something of Conference's get neutral wording: the example error codes in
`Error` and `ValidationBehavior`, the guests in `SystemIdentity` and `ForwardedHeadersSetup`, and the example address in
`UiCorsOptions`. The measured description of Render's proxy headers stays, because it explains the choice of header.

## R6. Moving the base class doesn't change the database

**Decision**: move `AuditableEntity` with no migration.

**Rationale**: tested on 2026-12-29 in a throwaway copy of the repository. After moving the five `Domain/Common` files to
`Shared.Domain`:

- Conference built with 0 errors;
- `dotnet ef migrations has-pending-model-changes` answered "No changes have been made to the model since the last migration";
- the idempotent script was byte for byte the same as the one from `main` (500 lines).

EF Core maps the base class's columns onto each entity and records only entity names, so the base class's own name appears in
no migration file. CI runs the same check on every PR.

## R7. One shared test project, without Docker

**Decision**: `shared/tests/Shared.UnitTests`, which references all four shared projects. No `Shared.IntegrationTests` for
now.

- **45 existing tests move** with their code: `ErrorTests` (2), `ResultTests` (6), `ValidationBehaviorTests` (5),
  `ListenPortTests` (12), `DatabaseOptionsTests` (12) and 8 of the 9 `ResultExtensionsTests`. Only names and locations change.
- **They stay in Conference**: the ninth `ResultExtensionsTests` case (it checks a presentation error), and every test that
  needs Conference's database or a running Conference API: `AuditInterceptorTests`, `UiCorsOptionsTests`, `CorsTests` and the
  rate limit tests. They now prove that Conference uses the shared code correctly.
- **New tests** cover pieces that so far were tested only through Conference (FR-012): the audit step, the CORS check, the
  forwarded headers, and the two registration methods. One more test checks that `Shared.Domain` references nothing but the
  .NET runtime (FR-009).

**Testing the audit step without a database**: the test context uses the PostgreSQL provider with an address that is never
contacted, and a second interceptor that ends the save after the audit step ran (`SuppressWithResult`). Tried on 2026-12-29:
the values were filled in and nothing connected. The tests against a real PostgreSQL stay in Conference.

**Alternatives considered**: a `Shared.IntegrationTests` with its own PostgreSQL container (repeats what Conference's tests
prove, and adds a container to CI); the EF Core in-memory or SQLite provider (a new package, and it behaves differently from
PostgreSQL); leaving all tests in Conference (fails FR-012, and identity would depend on Conference's tests).

## R8. A separate CI workflow for `shared/`

**Decision**: `.github/workflows/shared-ci.yml` with two jobs, `Shared – detect changes` and `Shared – build and test`, built
like Conference's. `conference-ci.yml` doesn't change: it already runs for `shared/**`. The owner adds both new jobs to the
required checks after the merge.

**Rationale**: the shared tests must run once per PR however many APIs exist, and must block merging (FR-013). Conference's
job names are required checks, so leaving that file alone keeps the protection on `main` working during this feature.

The new workflow copies the "detect changes" step, about 40 lines. Extracting it into a script would change a required,
working check in the middle of a move. Do it when identity's workflow would become the third copy.

**Alternatives considered**: running the shared tests in Conference's job (no ruleset change, but they would run again for
every new API, and Conference's result would depend on tests that aren't its own); a workflow-level `paths` filter (a required
check that never starts blocks the PR).

## R9. Container build and solution filters

**Decision**:

- The Dockerfile copies the four shared `.csproj` files before the restore and the four folders before the publish.
- `.dockerignore` lets in those four folders by name, not `shared/`, so tests and specs stay out of the build.
- `conference.slnf` gets the four shared projects. A new `shared/shared.slnf` holds them plus `Shared.UnitTests`.
- `ARBCApps2.sln` gets a `shared` folder with all five projects.

**Rationale**: this is what the comments in those files and the coding standards ask for. A forgotten project fails the
`Conference – API container` check on the PR, before a release.

## R10. Delivery and release

**Decision**: one PR from `shared/common-libraries` with the spec, plan, tasks and code. One commit per shared project, so
the one-line `using` changes are easy to tell apart from real edits. After the merge, the owner adds the required checks, and
a `conference-migrate-*` tag releases Conference to its testing service, followed by the role walkthrough.

**Rationale**: the release runs only for commits on `main`, so it can't happen earlier. A code-only change needs a tag too;
its migration step applies nothing.

**Going back**: tag the previous `main` commit. The database didn't change, so the older version runs as it is.

**Alternatives considered**: one PR per project (four reviews and four full CI runs, and Conference would be half moved in
between).

## R11. What does not move

| Stays in Conference | Why |
| --- | --- |
| `JwtBearerSetup`, `AuthOptions` and its check | Step 4 replaces HS256 with identity's RS256 public key; moving it now means doing it twice |
| `HttpContextCurrentUser` | Reads Conference's access level from the token |
| CORS policy (methods, headers) and `HubOriginCheck` | Specific to Conference's requests and live updates; they read the shared settings |
| `RawBody`, rate limiting | Only Conference uses them |
| `UnitOfWork`, `Collations`, database retry settings | Not in the spec's list. Look at them again when identity needs the same |
