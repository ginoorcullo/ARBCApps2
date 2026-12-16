# ARBC Apps Hub Constitution

## Core Principles

### I. App Independence

Each app is a self-contained unit inside the hub.

- An app MUST NOT reference another app's .NET projects or web folders.
- An app MUST own its PostgreSQL schemas and migrations, and MUST NOT read or write another
  app's tables. Cross-app needs go through an API.
- Code needed by two or more apps MUST move to `shared/` (.NET), or to `packages/`,
  `web/src/core` or `web/src/shared` (TypeScript). Shared code MUST NOT contain app-specific
  business rules.
- A change for one app MUST stay inside that app's folder unless it deliberately moves code
  into shared code.

Rationale: independent apps can be built, tested, deployed and later split out (into their
own service or microfrontend) without rewrites, and one app's failure stays contained.

### II. Clean Architecture and CQRS

Every API (identity and each app) follows the same layered structure.

- Layers are `Domain`, `Application`, `Infrastructure` and `Api`. Dependencies point inward
  only: Domain depends on nothing except `shared/` primitives; Application on Domain;
  Infrastructure on Application and Domain; Api is the composition root.
- Each use case is one MediatR command or query record with one handler. Commands change state
  through domain entities; queries never modify state.
- Business rules MUST live in Domain entities, not in handlers, controllers or Infrastructure.
- EF Core MUST stay in Infrastructure. Controllers MUST stay thin and expose DTOs, never
  domain entities.

Rationale: one consistent shape across apps lets three people, and AI assistants, move between
apps without relearning the codebase.

### III. Explicit Results and Validated Input

Expected failures are values, not exceptions.

- Validation, not-found and conflict outcomes MUST be returned as `Result` / `Result<T>`,
  defined once in `shared/`. Exceptions are reserved for unexpected or programmer errors.
- Every command and query with input MUST have a FluentValidation validator, run before the
  handler by the shared `ValidationBehavior`.
- Only the Api layer maps failures to HTTP responses, as `ProblemDetails`. The web app maps
  `ProblemDetails` in one place, the shared API client in `packages/api-client`.

Rationale: callers see every expected failure in the type system, and clients get one
consistent error format from every app.

### IV. Tested Behavior

Behavior is proven by automated tests before it merges.

- Every handler, validator and domain rule MUST have unit tests (NUnit 4). Every API endpoint
  added or changed MUST have an API test.
- Database tests MUST run against a Testcontainers PostgreSQL, never against Neon.
- Every hook, API-client function and non-trivial component MUST have a Vitest test next to
  it (React Testing Library for components), with HTTP mocked at the API-client boundary.
- CI MUST pass for every PR before merge.

Rationale: with a small team and AI-assisted code, tests are the main guard against
regressions that a reviewer cannot spot in a diff.

### V. Secure by Default

The repository is public and every app shares one login.

- Secrets (connection strings, signing keys, deploy hooks, storage keys, passwords) MUST NOT
  be committed anywhere, including examples, tests and docs. They live in `dotnet
  user-secrets` locally and in host environment variables or GitHub secrets.
- Only the identity API issues tokens (RS256). App APIs MUST validate tokens with the public
  key and enforce their own per-app roles.
- Anonymous endpoints MUST be explicit (`[AllowAnonymous]`) and justified by the use case.
- CORS MUST use an explicit allow-list of known origins; `AllowAnyOrigin` is forbidden in
  production.

Rationale: anything committed to a public repo is permanently exposed, and a flaw in shared
authentication affects every app at once.

### VI. Simplicity First

Choose the simplest design that meets today's need.

- New NuGet or npm packages require approval, naming the package and why it is needed.
- Extra infrastructure (microfrontends, additional services, message queues, caches) MUST NOT
  be introduced without a concrete, current need recorded in the plan's Complexity Tracking.
- Prefer extending an existing app or shared library over creating a new project.

Rationale: every moving part costs a three-person team time to learn, run and upgrade.

## Platform and Technology Constraints

- **Back end:** .NET 10, ASP.NET Core controllers, MediatR, FluentValidation, EF Core with
  Npgsql. `Nullable` and `ImplicitUsings` enabled in every project.
- **Front end:** React with strict TypeScript, built with Vite, using the libraries pinned in
  `ai-context/react-standards.md` (React Router, TanStack Query, React Hook Form + Zod, MUI).
  Apps are lazy-loaded routes in one React app. Layouts are mobile-first.
- **Shared TypeScript:** API clients, DTO types and schemas, and data hooks live in `packages/`
  and MUST NOT depend on the DOM, MUI or browser-only APIs, so a future Expo (React Native)
  mobile app can reuse them.
- **Data:** Neon PostgreSQL. Migrations are committed, backward compatible, and MUST NOT run
  at API startup; they are applied by CI as idempotent scripts, triggered per app by tag.
- **Hosting:** APIs ship as Docker images on Render; the web app is a static build served by Cloudflare (Workers static assets);
  files and audio live in Cloudflare R2 behind its CDN, and APIs store only file details and
  URLs. Configuration comes from environment variables, so any host that runs Docker images
  can replace Render.
- Detailed rules live in `ai-context/coding-standards.md`, `ai-context/react-standards.md`
  and `ai-context/hosting.md`.

## Development Workflow and Quality Gates

- `main` is the only long-lived branch. All changes reach it through a pull request; direct
  pushes to `main` are not allowed.
- Branches are short-lived and named `<area>/<short-name>`.
- Every feature MUST be documented with a Spec Kit spec (see Feature Documentation below).
- Every plan MUST pass the Constitution Check. Any violation MUST be recorded and justified in
  the plan's Complexity Tracking table, or the design changes.
- Changes touching many files or crossing layers or apps need a short written plan approved
  before implementation.
- Reviewers MUST check each PR for secrets, app-boundary violations and missing tests.

## Feature Documentation

Every feature added to or changed in the hub is documented where its code lives.

- **What counts as a feature:** new or changed user-visible behavior, a new or changed API
  endpoint or contract, a database schema change, or a new app, page or screen.
- **Where the spec lives:** in the specs folder of the area that owns the code:
  `apps/<app>/specs/`, `identity/specs/`, `shared/specs/` or `web/specs/`. Work that spans
  several areas goes in the root `specs/`. Folders are named `NNN-<feature>`, numbered
  sequentially within each specs folder.
- **What it contains:** at least `spec.md`, `plan.md` and `tasks.md` from the Spec Kit flow.
- **When:** the spec MUST be merged before, or in the same PR as, the implementation. A PR
  that implements a feature MUST link its spec folder.
- **Later changes:** changing a documented feature's behavior needs a new spec that references
  the earlier one, so the history of decisions stays readable.
- **Exempt:** bug fixes that restore already-specified behavior, refactors with no behavior
  change, dependency updates, documentation, test-only and CI-only changes. An exempt PR MUST
  state which exemption applies.

Rationale: each app's folder carries its own record of what it does and why, so any team
member or AI assistant can work on an app without relying on memory or chat history.

## Governance

- This constitution takes precedence over other practices in this repository. The
  `ai-context/` files and `CLAUDE.md` hold the detailed rules and MUST stay consistent with it;
  if they conflict, the conflict is fixed in the same PR that finds it.
- Amendments are made through a pull request that updates this file, states the reason, and
  updates any affected `ai-context/` files or templates.
- Versioning follows semantic versioning: MAJOR for removing or redefining a principle, MINOR
  for adding a principle or section or materially expanding guidance, PATCH for clarifications
  and wording.
- Compliance is reviewed in every PR review and in every plan's Constitution Check.

**Version**: 1.3.0 | **Ratified**: 2026-12-08 | **Last Amended**: 2026-12-16
