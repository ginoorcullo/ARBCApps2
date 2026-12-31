# Coding Standards

Applies to all C# code in this repo (.NET 10, `Nullable` and `ImplicitUsings` enabled): `identity/`, every `apps/<app>/` and `shared/`.

## Language and style

- Use **file-scoped namespaces** (`namespace Conference.Domain;`), never block-scoped.
- Use **primary constructors** for classes that take injected dependencies, and **records** for DTOs, commands, queries, and value objects.
- Use **explicit types** instead of `var`. Exception: the target type is a `new` expression that makes it redundant (use target-typed `new()` there).
- Async methods end in `Async` and take a `CancellationToken` as the last parameter. Pass it through to every awaited call.
- Respect nullable annotations. Do not suppress warnings with `!` unless a comment explains why it is safe.

## Documentation

- Every `public` type and member gets an XML doc comment (`<summary>`, plus `<param>`/`<returns>` where they add information).
- Outside public API, comment only the non-obvious *why*, never the *what*.

## Error handling

- Use the **Result pattern** for expected failures (validation, not found, conflict). Methods return `Result` / `Result<T>`, defined once in `shared/`.
- Throw exceptions only for unexpected or programmer errors, not for control flow.
- The API layer maps `Result` failures to HTTP responses (`ProblemDetails`); lower layers never reference HTTP types.

## Libraries and patterns

- **MediatR** for CQRS: one command/query record plus one handler per use case, in the app's `Application` project. Pinned to the version used in ARBCApps (12.5.0); changing it needs approval.
- **FluentValidation** for request validation, one validator per command/query, run before the handler by the shared `ValidationBehavior`, which returns a failed `Result` instead of throwing.
- **EF Core** for persistence, confined to `Infrastructure` projects. Domain and Application must not reference EF Core.
- **Npgsql** (`Npgsql.EntityFrameworkCore.PostgreSQL`) is the EF Core provider, because the database is Neon (PostgreSQL).
- Ask before adding any other NuGet package.

## Architecture

- Every API (identity and each app) follows **Clean Architecture** with the **CQRS** pattern:
  - `<App>.Domain`: entities and business rules, no dependencies (except `Shared.Domain`).
  - `<App>.Application`: use cases; depends on Domain only.
  - `<App>.Infrastructure`: persistence and external services; depends on Application and Domain.
  - `<App>.Api`: controllers and composition root.
- **Shared libraries:** there is one per layer, and each layer references only its own: `Shared.Domain` from Domain, `Shared.Application` from Application, `Shared.Infrastructure` from Infrastructure, `Shared.Api` from Api. `Shared.Domain` never gets a package, because every Domain project would inherit it. What each one offers is in `shared/README.md`.
- **Solution filters:** each API folder has a solution filter that loads only its own projects plus the `shared/` projects it uses: `apps/<app>/<app>.slnf` and `identity/identity.slnf`, pointing at `../../ARBCApps2.sln` (or `../ARBCApps2.sln`). Open the filter in the IDE to work on one app, and use it for per-app builds and tests (`dotnet test apps/conference/conference.slnf`). Add a new project to its app's filter when adding it to the solution. `shared/shared.slnf` does the same for the shared libraries and their tests.
- **App boundaries:** an app never references another app's projects. Code needed by two apps moves to a `shared/` library. Shared libraries contain no app-specific business rules.
- Each app has its own `DbContext`, its own PostgreSQL schemas and its own migrations. It never queries another app's tables; cross-app needs go through an API.
- **Commands** change state and return a `Result` (or `Result<T>` with an id/DTO). **Queries** read state and never modify it. Keep them in separate types and handlers.
- Queries may read through EF Core projections straight to DTOs. Commands go through domain entities so business rules are enforced.
- Business rules live in Domain entities, not in handlers, controllers, or Infrastructure.

## Authentication

- Only `identity/` issues tokens. App APIs validate access tokens with identity's public key by calling `AddHubAuthentication(configuration, "<app>")` from `Shared.Api`, and never set up JWT bearer themselves. Conference still has its own setup until it switches over in step 4.
- The token has one role claim per app, `role.<app>` (for example `role.conference`: `Host`), and none for an app where the person has no role. `RequireRole` sees only the app's own claim. Each app defines and enforces its own policies.
- Claim names come from `HubClaims` in `Shared.Domain`, never from text in the code.
- Anonymous endpoints (like a guest question form) are allowed when the use case calls for it, and are marked explicitly with `[AllowAnonymous]`.

## API (controller-based)

- APIs use **controllers** (`[ApiController]`, classes deriving from `ControllerBase`), not minimal APIs.
- Controllers stay thin: bind the request, send a command/query through MediatR, and map the `Result` to an HTTP response. No business logic and no EF Core in controllers.
- Use `[Route("api/<app>/[controller]")]` with attribute routing and explicit HTTP verb attributes, so routes stay unique if apps share a host. Return `ActionResult<T>` and set `[ProducesResponseType]` for each status code.
- Controllers live in `<App>.Api/Controllers`, one per resource, named `<Resource>Controller`.
- Name each action after the use case it sends: the command or query name without the `Command`/`Query` suffix (`GetDisplayQuery` → `GetDisplay`), so an action and its feature folder in `Application` are easy to link.
- Request DTOs use nullable properties (`string?`) so missing fields reach FluentValidation instead of `[ApiController]`'s own 400.
- Controllers expose request/response DTOs, never domain entities.

## Tests

- NUnit 4, **two test projects per API** (each app, and identity), in its `tests/` folder:
  - `<App>.UnitTests`: domain and application tests, in `Domain/` and `Application/` folders. Fast, no Docker. References only `<App>.Domain` and `<App>.Application`.
  - `<App>.IntegrationTests`: database, infrastructure and API tests, in `Database/`, `Infrastructure/` and `Api/` folders. Needs Docker (Testcontainers PostgreSQL). References `<App>.Api`.
- Group tests by **whether they need Docker**, not by layer: run `<App>.UnitTests` alone for quick feedback, and both projects before a PR.
- Keep each `[SetUpFixture]` that starts a container in its own namespace (`…IntegrationTests.Database`, `…IntegrationTests.Api.Endpoints`), since NUnit scopes it to that namespace.
- Infrastructure tests that need no Docker go in `<App>.IntegrationTests/Infrastructure/` (namespace `…IntegrationTests.Infrastructure`, with no container fixture), because `UnitTests` doesn't reference Infrastructure. No `[SetUpFixture]` sits at the `…IntegrationTests` root namespace, since it would cover these tests too. A test class there that does need a container starts it in its own `[OneTimeSetUp]`.
- The shared libraries have one test project, `shared/tests/Shared.UnitTests`. It may reference all four libraries, Infrastructure and Api included, because none of its tests need Docker. A shared test that does need Docker goes in a separate `Shared.IntegrationTests`.
- Database tests run against a Testcontainers PostgreSQL, never against Neon.
