# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project status

ARBCApps2 is the **ARBC Apps Hub**: one React web app with one login that launches several apps, each with its own .NET 10 API and database schema. It replaces the old ARBCApps repo, where each app lived on its own long-lived branch.

- **Now:** Conference Ask Us (back end) is in `apps/conference/`, with its CI and migrate workflows. The code every API needs is in `shared/` (migration step 3), and Conference uses it from there. The old service keeps serving users until cutover.
- **In progress (step 4):** sign-in moves to `identity/` (solution filter `identity/identity.slnf`, own CI workflow). Signing in, sessions, passwords and the first hub admin work there. Managing accounts, moving Conference's accounts and hosting come next. Conference still signs its own users in until it switches over.
- **Planned apps:** Hymns, Finance, and a new Sermons app (mobile-first pilot, likely an Expo app reusing `packages/`). Hymns is being rewritten, and its bulletin feature becomes a separate Bulletin app.
- **To-do list:** `documentation/todo.md` has the checklist for each step and the work parked for later. Read it when asked what's next, and tick an item in the same PR that finishes it.

## Architecture

- **Identity API** (`identity/`) signs JWT access tokens with a private key (RS256) and issues rotating refresh tokens. Roles are per app (a user can be Host in Conference and Admin in Hymns).
- **App APIs** (`apps/<app>/`) only validate tokens with the public key. Each follows Clean Architecture: `<App>.Domain`, `<App>.Application`, `<App>.Infrastructure`, `<App>.Api`, plus two NUnit test projects: `<App>.UnitTests` (no Docker) and `<App>.IntegrationTests` (Testcontainers).
- **Shared libraries** (`shared/`) hold code repeated across APIs, one library per layer: `Shared.Domain` (`Result`/`Error`, audited entity, token claim names), `Shared.Application` (validation behavior), `Shared.Infrastructure` (audit interceptor, connection string check, retry settings) and `Shared.Api` (access token check, `ProblemDetails` mapping, port, proxy headers, CORS check, `/health`). See `shared/README.md`.
- **Hosting model (not decided yet):** one Render service per app API, or a modular monolith where one host loads every app's controllers and DbContext (fewer cold starts). Identity stays a separate service either way. Keep apps independent so either works.
- **Web** (`web/`) is one React app built with Vite. Each app is a lazy-loaded route. No microfrontends for now; see `ai-context/react-standards.md`.
- **Shared TypeScript** (`packages/`): API clients, DTO types and Zod schemas, and data hooks, free of DOM code so a future Expo mobile app can reuse them.
- **Data:** one Neon project; each app (and identity) owns its schemas and never reads another app's tables.
- **Files and audio:** Cloudflare R2 behind its CDN. APIs store only file details and URLs.

### Boundary rules

- An app never references another app's projects (.NET) or folders (web). Shared code goes to `shared/` (.NET), or to `packages/`, `web/src/core` and `web/src/shared` (TypeScript).
- New .NET projects must be added to `ARBCApps2.sln` under the matching solution folder, and to their area's solution filter (`apps/<app>/<app>.slnf`, `identity/identity.slnf`, `shared/shared.slnf`).

## Branches and deployments

- `main` is the only long-lived branch and the target for PRs. Use short-lived branches named `<area>/<short-name>` (e.g. `conference/queue-reorder`, `web/launcher-page`).
- Each deployable watches its own folder on `main`: the web app (`web/`, `packages/`), the identity API (`identity/`, `shared/`), each app API (`apps/<app>/`, `shared/`).
- Migrations never run at API startup. Each app has its own migrate workflow, triggered by a tag such as `conference-migrate-*`; it applies the idempotent script to Neon, then triggers that API's Render deploy. See `ai-context/hosting.md`.

## Spec Kit

Features are planned with Spec Kit 1.2.6 (PowerShell scripts, Claude skills in `.claude/skills/speckit-*`).

- Flow: `/speckit-specify` → `/speckit-clarify` → `/speckit-plan` → `/speckit-tasks` → `/speckit-implement`.
- **Every feature needs a spec** in the specs folder of the area that owns the code (constitution, Feature Documentation): `apps/<app>/specs/`, `identity/specs/`, `shared/specs/` or `web/specs/`. Only work spanning several areas goes in the root `specs/`.
- **Always set the folder when running `/speckit-specify`:** pass `SPECIFY_FEATURE_DIRECTORY=<area>/specs/NNN-<feature>` (e.g. `apps/conference/specs/001-move-to-hub`). Without it, Spec Kit falls back to the root `specs/`. Pick `NNN` as the next number in that area's specs folder; Spec Kit's auto-numbering only scans the root. If the owning area is unclear, ask.
- One Spec Kit install at the root serves every area. `/speckit-plan`, `/speckit-tasks` and `/speckit-implement` follow the folder saved in `.specify/feature.json`.
- Before implementing a feature, check that its spec exists; if not, run `/speckit-specify` first or confirm the change is exempt.
- Spec Kit does not create git branches. Branches still follow `<area>/<short-name>`.
- Specs and plans go through PRs like code, and a feature PR links its spec folder.
- Plans are checked against `.specify/memory/constitution.md`, which must stay consistent with the `ai-context/` standards.

## Gotchas

- **The repo is public.** Secrets live only in `dotnet user-secrets` and host environment variables. Check every diff for connection strings, keys and passwords before committing.

## AI-Context Files

Before starting any task, read the following files to get the full context of the project:

- @documentation/architecture.md — the hub's architecture, decisions and reasons, migration plan, open questions
- @ai-context/ai-interaction.md — how Claude should behave: questions, scope, teaching, approvals
- @ai-context/coding-standards.md — C# style, error handling, libraries, layer rules
- @ai-context/react-standards.md — pinned libraries, hub structure, `packages/` rule, components, state, testing, upgrades (web/, packages/)
- @ai-context/hosting.md — Neon, Render, Cloudflare (web app and R2): secrets, migrations, deployments
