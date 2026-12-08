# ARBC Apps Hub

One website with one login that launches several church apps. Each app keeps its own .NET back end and its own database schema.

| Part | Stack | Hosting |
|------|-------|---------|
| Web app (shell + every app's pages) | Angular 22, Angular Material | Netlify |
| Identity API (login, tokens, users, roles per app) | .NET 10 | Render (Docker) |
| App APIs (Clean Architecture + CQRS) | .NET 10 | Render (Docker) |
| Database | PostgreSQL | Neon |
| Files and audio | Object storage + CDN | Cloudflare R2 |

## Repository layout

```
identity/          Identity API: Domain / Application / Infrastructure / Api + tests
apps/<app>/        One folder per app: Domain / Application / Infrastructure / Api + tests
shared/            .NET libraries shared by every API (Result, auth setup, audit, validation)
web/               Angular app
  src/app/shell/       login, launcher, routing to each app
  src/app/apps/<app>/  one folder per app, lazy-loaded
  src/app/core/        interceptors, guards, auth state
  src/app/shared/      reusable components, pipes, models
.github/workflows/ CI and migrate workflows, one set per deployable, filtered by path
ai-context/        Standards for people and AI assistants working in this repo
```

Apps never reference each other, in .NET or in Angular. Anything two apps need goes into `shared/` (or `web/src/app/core` / `shared` on the front end).

## Status

Skeleton only. The migration from the old ARBCApps repo happens app by app; Conference Ask Us moves first and its auth becomes `identity/`.

## Working in this repo

- `main` is the only long-lived branch. Work on a short-lived branch and open a PR; PRs are reviewed before they merge.
- **This repository is public.** Never commit connection strings, signing keys, passwords or `.env` files. Use `dotnet user-secrets` locally and environment variables on Render and Netlify.
- Read `documentation/architecture.md` for the overall design, and `CLAUDE.md` plus the files in `ai-context/` before starting work.
