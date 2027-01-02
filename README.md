# ARBC Apps Hub

One website with one login that launches several church apps. Each app keeps its own .NET back end and its own database schema.

| Part | Stack | Hosting |
|------|-------|---------|
| Web app (shell + every app's pages) | React, Vite, MUI | Cloudflare (Workers static assets) |
| Identity API (login, tokens, users, roles per app) | .NET 10 | Render (Docker) |
| App APIs (Clean Architecture + CQRS) | .NET 10 | Render (Docker) |
| Database | PostgreSQL | Neon |
| Files and audio | Object storage + CDN | Cloudflare R2 |

## Repository layout

```
identity/          Identity API: Domain / Application / Infrastructure / Api + tests
apps/<app>/        One folder per app: Domain / Application / Infrastructure / Api + tests
shared/            .NET libraries shared by every API (Result, auth setup, audit, validation)
web/               React app (Vite)
  src/shell/           login, launcher, routing to each app
  src/apps/<app>/      one folder per app, lazy-loaded
  src/core/            query client, auth provider, theme
  src/shared/          reusable components
packages/          TypeScript shared by web and a future mobile app: models, api-client, hooks
.github/workflows/ CI and migrate workflows, one set per deployable, filtered by path
ai-context/        Standards for people and AI assistants working in this repo
```

Apps never reference each other, in .NET or on the web. Anything two apps need goes into `shared/` (.NET) or `packages/` / `web/src/core` / `web/src/shared` (TypeScript).

## Status

The migration from the old ARBCApps repo happens app by app. The Conference Ask Us back end is here ([apps/conference](apps/conference/README.md)), sign-in is a service of its own ([identity](identity/README.md)), and the code every API needs is in [shared](shared/README.md). All of it runs for testing only. Next comes the web app. The full checklist is in [documentation/todo.md](documentation/todo.md).

## Working in this repo

- `main` is the only long-lived branch. Work on a short-lived branch and open a PR; PRs are reviewed before they merge.
- **This repository is public.** Never commit connection strings, signing keys, passwords or `.env` files. Use `dotnet user-secrets` locally and environment variables on Render and Cloudflare.
- Read `documentation/architecture.md` for the overall design, and `CLAUDE.md` plus the files in `ai-context/` before starting work.
