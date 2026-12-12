# Hosting and Deployment

Applies to how the database, APIs, web app and files are hosted and deployed.

| Part | Platform | Notes |
|------|----------|-------|
| Database | Neon | Serverless PostgreSQL, one project for the hub |
| Identity API | Render | ASP.NET Core web service (Docker) |
| App APIs | Render | ASP.NET Core web services (Docker); one per app, or one shared host (not decided yet) |
| Web app | Netlify | React static build from Vite (`web/`) |
| Files and audio | Cloudflare R2 | Object storage behind Cloudflare's CDN |

## Secrets (public repository)

- This repository is public. Connection strings, signing keys, deploy hooks, R2 keys and passwords are **never** committed, not even in examples or tests.
- Locally: `dotnet user-secrets`. On Render and Netlify: environment variables (`__` for nested keys). In GitHub Actions: repository or environment secrets.
- Use obvious placeholders in docs (`<Neon pooled string>`), never real values.

## Database (Neon)

- Each app and identity own their schemas. No app reads another app's tables.
- Keep EF Core's default naming (PascalCase tables and columns). Quote identifiers when writing raw SQL.
- Neon requires TLS: keep `SSL Mode=Require` in the connection string.
- Running APIs use Neon's **pooled** connection string (`-pooler` host). Migrations use the **direct** (non-pooled) connection string.
- Neon compute scales to zero, so the first request after idle can be slow or fail. Enable EF Core's `EnableRetryOnFailure`, and wrap own transactions in the execution strategy.
- Migrations live in each app's `Infrastructure` project and are committed. Never apply them at API startup.
- Make migrations backward compatible so the previous API version keeps working during the rollout.

## Deployments

Each deployable watches its own folder on `main`; nothing deploys from other branches.

| Deployable | Triggered by | How |
|------------|--------------|-----|
| Web app (Netlify) | Changes in `web/` or `packages/` | Base directory `web/`, ignore-build check when neither changed |
| Identity API (Render) | Changes in `identity/` or `shared/` | Auto-deploy off; deploy hook called from CI |
| App API (Render) | Changes in `apps/<app>/` or `shared/` | Auto-deploy off; deploy hook called from CI |
| Migrations, per app | A tag such as `conference-migrate-*` or `identity-migrate-*` | One workflow per app: apply the idempotent script to Neon's direct connection, then trigger that API's deploy |

- CI builds and tests only the parts a PR touches (path filters); a change under `shared/` runs every API's tests.
- CI produces each app's idempotent migration script (`dotnet ef migrations script --idempotent`) for review; it never touches Neon.
- Because the repo is public, GitHub environments with required reviewers are available and can gate the migrate workflows in addition to the tag.

## APIs (Render)

- Render has no native .NET runtime, so each API ships as a **Docker** image.
- Bind to the port Render provides via `PORT` (`ASPNETCORE_URLS=http://+:$PORT`), never a hard-coded port.
- Enable `UseForwardedHeaders`, since Render terminates TLS at its proxy.
- Expose `/health` on every API and configure it as Render's health check path.
- All configuration comes from environment variables. No environment-specific values in `appsettings.json`.
- Configure **CORS** with an explicit allow-list of the Netlify origin(s) (and later any mobile app origins), read from configuration. Never `AllowAnyOrigin` in production.
- The free tier spins down when idle. Don't rely on in-memory state or background timers surviving between requests.
- Keep everything as Docker images with config in environment variables, so moving to another host (for example a VPS) only changes where the images run.

## Web app (Netlify)

- Netlify hosts static files only; the app calls the APIs over HTTPS using configurable base URLs (Vite `VITE_*` environment variables set in Netlify).
- Add a SPA fallback redirect (`/* /index.html 200`) so deep links work.

## Files and audio (Cloudflare R2)

- Uploads, images and audio (such as sermon recordings) live in R2 behind Cloudflare's CDN.
- APIs store file details and URLs only. Files never pass through Render or Neon.
