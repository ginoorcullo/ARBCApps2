# Hosting and Deployment

Applies to how the database, APIs, web app and files are hosted and deployed.

| Part | Platform | Notes |
|------|----------|-------|
| Database | Neon | Serverless PostgreSQL, one project for the hub |
| Identity API | Render | ASP.NET Core web service (Docker) |
| App APIs | Render | ASP.NET Core web services (Docker); one per app, or one shared host (not decided yet) |
| Web app | Cloudflare | React static build from Vite (`web/`), served as Workers static assets |
| Files and audio | Cloudflare R2 | Object storage behind Cloudflare's CDN |

## Secrets (public repository)

- This repository is public. Connection strings, signing keys, deploy hooks, R2 keys and passwords are **never** committed, not even in examples or tests.
- Locally: `dotnet user-secrets`. On Render: environment variables (`__` for nested keys). On Cloudflare: build variables for the web app. In GitHub Actions: repository or environment secrets.
- Use obvious placeholders in docs (`<Neon pooled string>`), never real values.

## Database (Neon)

- Each app and identity own their schemas. No app reads another app's tables.
- Identity has its own database, `identity`, on the same Neon branch as Conference's.
- **Each service signs in with its own limited role** (`identity_app`, `conference_app`). It reads and writes its own rows, can't
  open the other service's database, and can't create, change or drop a table. Make these roles with SQL
  (`identity/tools/Initialize-IdentityDatabase.ps1`), never in Neon's console: a role made there can read every database of the
  project. Conference switches to `conference_app` at the end of step 4.
- **Migrations use the role that owns the database**, the branch's own role. Always the same one: the limited roles only get
  rights to new tables that this role creates. Its connection string is a GitHub secret and is never set on Render.
- Keep EF Core's default naming (PascalCase tables and columns). Quote identifiers when writing raw SQL.
- Neon requires TLS. Hosted APIs use `SSL Mode=VerifyFull;Channel Binding=Require`, which encrypts and also checks that the server is really Neon. `SSL Mode=Require` only encrypts; it is the least an API may accept at startup.
- Running APIs use Neon's **pooled** connection string (`-pooler` host). Migrations use the **direct** (non-pooled) connection string.
- Neon compute scales to zero, so the first request after idle can be slow or fail. Enable EF Core's `EnableRetryOnFailure`, and wrap own transactions in the execution strategy.
- Migrations live in each app's `Infrastructure` project and are committed. Never apply them at API startup.
- Make migrations backward compatible so the previous API version keeps working during the rollout.

## Deployments

Each deployable watches its own folder on `main`; nothing deploys from other branches.

| Deployable | Triggered by | How |
|------------|--------------|-----|
| Web app (Cloudflare) | Changes in `web/` or `packages/` | Workers Builds connected to the repo, root directory `web/`, build watch paths limited to `web/` and `packages/` |
| Identity API (Render) | Changes in `identity/` or `shared/` | Auto-deploy off; deploy hook called from CI |
| App API (Render) | Changes in `apps/<app>/` or `shared/` | Auto-deploy off; deploy hook called from CI |
| Migrations, per app | A tag such as `conference-migrate-*` or `identity-migrate-*` | One short workflow per app, which calls `release-api.yml`: apply the idempotent script to Neon's direct connection, then trigger that API's deploy and wait until it is live |

- CI builds and tests only the parts a PR touches (path filters); a change under `shared/` runs every API's tests.
- CI produces each app's idempotent migration script (`dotnet ef migrations script --idempotent`) for review; it never touches Neon.
- When a release changes both identity and an app, release identity first.
- Because the repo is public, GitHub environments with required reviewers are available and can gate the migrate workflows in addition to the tag.

## APIs (Render)

- Render has no native .NET runtime, so each API ships as a **Docker** image.
- Bind to the port Render provides via `PORT` (`ASPNETCORE_URLS=http://+:$PORT`), never a hard-coded port.
- Enable `UseForwardedHeaders`, since Render terminates TLS at its proxy.
- Expose `/health` on every API and configure it as Render's health check path.
- All configuration comes from environment variables. No environment-specific values in `appsettings.json`.
- Configure **CORS** with an explicit allow-list of the web app's origins (production domain, and preview URLs where previews call that API) and later any mobile app origins, read from configuration. Never `AllowAnyOrigin` in production.
- The free tier spins down when idle. Don't rely on in-memory state or background timers surviving between requests.
- Keep everything as Docker images with config in environment variables, so moving to another host (for example a VPS) only changes where the images run.

## Web app (Cloudflare)

- Served as **Workers static assets**: static files only, no server code. Requests to static assets are free and unlimited, unlike Netlify's credit-based free plan, which caps production deploys.
- A Wrangler config in `web/` (`web/wrangler.jsonc`) describes the build output and serves assets in **single-page-application** mode, so deep links fall back to `index.html`.
- The app calls the APIs over HTTPS using configurable base URLs: Vite `VITE_*` variables, set as **build variables** in Workers Builds (Vite bakes them in at build time; they are not secrets).
- **Previews:** builds of non-production branches create a Preview URL for each PR. Previews call the production APIs unless their build variables point to a staging API; decide per feature, and add preview origins to an API's CORS allow-list only if previews must call it.
- Keep the app a plain static build. Adding Worker code (server logic on Cloudflare) needs approval, since the back end is .NET on Render.

## Files and audio (Cloudflare R2)

- Uploads, images and audio (such as sermon recordings) live in R2 behind Cloudflare's CDN.
- APIs store file details and URLs only. Files never pass through Render or Neon.
