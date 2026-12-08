# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project status

ARBCApps2 is the **ARBC Apps Hub**: one Angular web app with one login that launches several apps, each with its own .NET 10 API and database schema. It replaces the old ARBCApps repo, where each app lived on its own long-lived branch.

- **Now:** repository skeleton, Spec Kit 1.2.6 and a ratified constitution (v1.0.0). No projects yet.
- **Next:** CI skeleton, then Conference Ask Us moves into `apps/conference/` and its auth is extracted into `identity/`.
- **Planned apps:** Conference Ask Us, Hymns, Finance, and a new Sermons app (mobile-first pilot, Angular + Capacitor if the audio spike passes).

## Architecture

- **Identity API** (`identity/`) signs JWT access tokens with a private key (RS256) and issues rotating refresh tokens. Roles are per app (a user can be Host in Conference and Admin in Hymns).
- **App APIs** (`apps/<app>/`) only validate tokens with the public key. Each follows Clean Architecture: `<App>.Domain`, `<App>.Application`, `<App>.Infrastructure`, `<App>.Api`, plus NUnit test projects.
- **Shared libraries** (`shared/`) hold code repeated across APIs: `Result`/`Error`, JWT validation setup, the audit interceptor, the validation behavior, startup checks.
- **Hosting model (not decided yet):** one Render service per app API, or a modular monolith where one host loads every app's controllers and DbContext (fewer cold starts). Identity stays a separate service either way. Keep apps independent so either works.
- **Web** (`web/`) is one Angular app. Each app is a lazy-loaded route (`loadChildren`). No microfrontends for now; see `ai-context/angular-standards.md`.
- **Data:** one Neon project; each app (and identity) owns its schemas and never reads another app's tables.
- **Files and audio:** Cloudflare R2 behind its CDN. APIs store only file details and URLs.

### Boundary rules

- An app never references another app's projects (.NET) or folders (Angular). Shared code goes to `shared/`, or to `web/src/app/core` and `web/src/app/shared`.
- New .NET projects must be added to `ARBCApps2.sln` under the matching solution folder.

## Branches and deployments

- `main` is the only long-lived branch and the target for PRs. Use short-lived branches named `<area>/<short-name>` (e.g. `conference/queue-reorder`, `web/launcher-page`).
- Each deployable watches its own folder on `main`: the web app (`web/`), the identity API (`identity/`, `shared/`), each app API (`apps/<app>/`, `shared/`).
- Migrations never run at API startup. Each app has its own migrate workflow, triggered by a tag such as `conference-migrate-*`; it applies the idempotent script to Neon, then triggers that API's Render deploy. See `ai-context/hosting.md`.

## Spec Kit

Features are planned with Spec Kit 1.2.6 (PowerShell scripts, Claude skills in `.claude/skills/speckit-*`).

- Flow: `/speckit-specify` → `/speckit-clarify` → `/speckit-plan` → `/speckit-tasks` → `/speckit-implement`.
- Specs live in one root `specs/` folder. Put the app or area in the name: `specs/NNN-<app>-<feature>` (e.g. `specs/003-conference-move-to-hub`, `specs/004-identity-api`).
- Spec Kit does not create git branches; it tracks the current feature in `.specify/feature.json`. Branches still follow `<area>/<short-name>`.
- Specs and plans go through PRs like code.
- Plans are checked against `.specify/memory/constitution.md`, which must stay consistent with the `ai-context/` standards.

## Gotchas

- **The repo is public.** Secrets live only in `dotnet user-secrets` and host environment variables. Check every diff for connection strings, keys and passwords before committing.

## AI-Context Files

Before starting any task, read the following files to get the full context of the project:

- @documentation/architecture.md — the hub's architecture, decisions and reasons, migration plan, open questions
- @ai-context/ai-interaction.md — how Claude should behave: questions, scope, teaching, approvals
- @ai-context/coding-standards.md — C# style, error handling, libraries, layer rules
- @ai-context/angular-standards.md — Angular components, signals, hub structure, styling, testing (web/)
- @ai-context/hosting.md — Neon, Render, Netlify, Cloudflare R2: secrets, migrations, deployments
