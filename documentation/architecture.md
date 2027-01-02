# ARBC Apps Hub — Architecture

> Reference for people and AI assistants working in this repo. Exported from the team's
> architecture doc on 2026-12-08; this file is now the source of truth and changes through PRs.
> The rules that code must follow live in `.specify/memory/constitution.md` and `ai-context/`.

## Overview

The hub is one website with one login that launches several separate apps. Each app keeps its own .NET API and its own database schema. It moves from the ARBCApps repo, where each app lives on its own branch, to this repo, where every app lives in its own folder on one main branch.

Decided so far:

| Area | Decision | Why |
| --- | --- | --- |
| Hub model | One login + launcher; apps stay separate | One app breaking doesn't take down the others |
| Front end | React single-page app (Vite, MUI) | Opens a native mobile path later (Expo reusing shared logic); one teammate already knows React; Hymns is being rewritten anyway |
| Loading apps | Lazy-loaded routes inside one React app | Far less setup than microfrontends for a team of 3 |
| Mobile | Later, as an Expo (React Native) app reusing `packages/` | Native apps without rewriting API clients, types and data hooks |
| Back end | .NET, one API per app + one identity API | Keeps the Clean Architecture + CQRS layout already in use |
| Accounts | One account per person, with a role per app | One login for the whole hub; no role in an app means no access to it; guests need no account |
| Existing users | Copy Conference accounts once, keeping user IDs and password hashes | Audit columns store the IDs, and people keep their password; sessions aren't copied, so everyone signs in again once |
| Rejected | Angular, Vue, Next.js, Flutter, microfrontends | Angular and Vue only reach mobile through Capacitor web views; Next.js adds a second server next to .NET; Flutter shares no code with the web; microfrontends solve a many-team problem |
| Team | 3 developers, one repo | Folder ownership; UI, each API and migrations still deploy separately |

## Architecture

```
            React web app · Cloudflare
   ┌───────────────┬──────────────────┬────────────────────────┐
   │ Shell: login  │ Conference pages │ Other app pages (lazy) │
   │ + launcher    │                  │                        │
   └───────┬───────┴────────┬─────────┴───────────┬────────────┘
           │   HTTPS · JWT in Authorization header │
           ▼                ▼                      ▼
            .NET APIs · Render (Docker)
   ┌───────────────┬──────────────────┬────────────────────────┐
   │ Identity API  │ Conference API   │ Other app APIs         │
   │ signs tokens  │ checks tokens    │ check tokens           │
   │ (private key) │ (public key)     │ (public key)           │
   │ users, roles  │ questions, queue │ one per app            │
   │ per app       │ display          │                        │
   └───────┬───────┴────────┬─────────┴───────────┬────────────┘
           ▼                ▼                      ▼
            Neon PostgreSQL · one project
   ┌───────────────┬──────────────────┬────────────────────────┐
   │ Identity data │ Conference data  │ One schema set per app │
   └───────────────┴──────────────────┴────────────────────────┘

   Files and audio: Cloudflare R2 + CDN (APIs store only file details and URLs)
```

Each API talks only to its own data. Apps trust identity's public key, so none of them can mint tokens or read another app's tables.

## Front end

One React app built with Vite, following `ai-context/react-standards.md`: React Router, TanStack Query, React Hook Form + Zod, MUI. Each app is a lazy-loaded route whose code downloads only when someone first opens it.

```tsx
{ path: 'conference/*', lazy: () => import('./apps/conference/routes') }
// /conference/** loads the conference bundle on first visit only
```

- **Shell** (`web/src/shell`): login, the launcher page, the top bar, and router setup.
- **Apps** (`web/src/apps/<app>`): one folder per app with its own routes, pages and components.
- **Core and shared** (`web/src/core`, `web/src/shared`): the query client, auth provider, error boundary, MUI theme and reusable components.
- **Packages** (`packages/models`, `packages/api-client`, `packages/hooks`): DTO types and Zod schemas, typed API calls with `ProblemDetails` mapping and token refresh, and data hooks. No DOM or MUI code, so a future Expo app reuses them as they are.
- **Rule:** apps never import from other apps. Anything two apps need moves to `web/src/shared`, `web/src/core` or `packages/`. An ESLint rule enforces it.
- **Hosting:** a static build served by Cloudflare (Workers static assets) in single-page-application mode, so deep links work.
- **Team:** one teammate already knows React. The pinned libraries in the standards keep AI-assisted work from mixing alternatives.

### Why React (and what changed)

The first plan was Angular, mainly to keep the existing Hymns code. That reason went away: Hymns is being rewritten, and its bulletin feature becomes its own app. What remained decisive is mobile: Angular and Vue reach phones only through Capacitor web views, while React leads to native apps with Expo that reuse the web app's non-screen code. The cost is that React leaves more choices to us, so the standards pin one library per job and set rules for keeping upgrades small (Dependabot, one major at a time, libraries wrapped in our own hooks).

### Why Cloudflare for the web app

Netlify's free plan moved to monthly credits: 300 a month, with 15 per production deploy, so roughly 20 production deploys before bandwidth and requests. When credits run out, every site on the team is paused. With three people merging to `main` often, that ceiling is real. Cloudflare serves static assets free and without a request limit, and it already holds our files in R2. The trade-off is a little setup: a Wrangler config in `web/`, build variables, and preview URLs per PR. The APIs stay on Render, because Cloudflare's own compute (Workers) runs JavaScript, not .NET.

### Microfrontends: not yet

One React app with lazy-loaded apps for now. Microfrontends (Module Federation) would let apps build and deploy separately, but the costs outweigh the gains for a team of 3.

| Microfrontends would cost | Microfrontends would gain |
| --- | --- |
| Shared libraries (React, router, MUI) must stay on matching versions across separate builds | Each app deploys on its own schedule |
| Several dev servers, hosted sites, and version and URL wiring | A broken build in one app doesn't block the others |
| Auth state, query client and theme must be shared carefully, or login state breaks | Teams work without waiting on each other |

- **Enforce boundaries now:** ESLint `no-restricted-imports` fails the build if one app imports another.
- **Switch when:** an app needs its own deploy schedule, or the team grows enough that people block each other's releases. Each app folder then becomes a remote without a rewrite.

## Back end

A central identity API issues tokens, and every app API only checks them. That gives one login without the apps sharing tables.

- **Identity API:** sign-in, refresh tokens, lockout, password reset and user management. The Conference Ask Us auth feature (rotating refresh tokens, lockout, admin-only signup, reset codes) is the starting point.
- **Signing:** identity signs tokens with a private key, and app APIs validate with the public key (RS256). No app holds a secret that could mint tokens.
- **Roles per app:** each person has one account, and can be Host in Conference and Admin in another app. No role in an app means no access to it. The token carries roles per app, and each app enforces its own.
- **App APIs:** each keeps the Clean Architecture layout of Domain, Application, Infrastructure and Api, with MediatR, FluentValidation, EF Core on Npgsql and the Result pattern.
- **Shared libraries:** code repeated across APIs moves into shared projects, such as `Result`/`Error`, JWT validation setup, the audit interceptor, the validation behavior and common startup checks.
- **Guests:** an app can still expose anonymous endpoints, like Conference's guest question form.

## Data and hosting

Neon for data, Render for the APIs, Cloudflare for the React app and for files (R2).

| Part | Platform | Hub-specific notes |
| --- | --- | --- |
| Database | Neon (PostgreSQL) | One project; a database or schema set per app, plus one for identity. Apps never read each other's tables. |
| Identity API | Render (Docker) | Its own service; every login depends on it. |
| App APIs | Render (Docker) | One service per app, or one shared host (open question). On the free tier each service sleeps and cold-starts on its own. |
| Web app | Cloudflare (Workers static assets) | One static site, in the same Cloudflare account as R2. Static requests are free and unlimited. CORS on every API allows only its origins. |
| Files and audio | Cloudflare R2 + CDN | Uploads, images and sermon audio. APIs store only file details and URLs; files never pass through Render. Already in use for one app. |

**Custom domain (planned):** register one domain through Cloudflare Registrar (at-cost renewals, no markup, free WHOIS privacy, DNS already on Cloudflare) and give each part a subdomain: e.g. `apps.<domain>` for the web app on Cloudflare, `api.<domain>` (or one per app) for the .NET APIs on Render, and `media.<domain>` for R2 audio and files. CORS allow-lists then only list our own origins. Check that the chosen extension is supported by Cloudflare Registrar (some country domains aren't); avoid registrars whose cheap first year renews at roughly double.

Existing rules still apply: migrations run from CI before deploys, never at startup; connection strings and keys stay in user-secrets and environment variables; `/health` on every API.

Cost check: several free Render services mean several cold starts. One option is to host small apps together in a single API process to start with, then split them later.

## Repo layout and team workflow

One repo and one main branch, with each app in its own folder. That replaces the old one-branch-per-app setup.

```
ARBCApps2/
  identity/          Identity API (Domain/Application/Infrastructure/Api + tests)
    specs/           identity features
  apps/
    conference/      Conference Ask Us API + tests
      specs/         Conference features: NNN-<feature>
    <next-app>/
  shared/            .NET shared libraries
    specs/           shared library features
  web/
    specs/           shell and cross-app UI features
    src/shell/       login, launcher, routing
    src/apps/<app>/  one folder per app
    src/core/        query client, auth provider, theme
    src/shared/      reusable components
  packages/          TypeScript shared by web and a future mobile app
    models/          DTO types and Zod schemas
    api-client/      typed API calls, ProblemDetails, tokens
    hooks/           data hooks and auth state (no DOM code)
  specs/             hub-wide features that span several areas
  .github/workflows/ CI + migrate workflows per API, filtered by path
  ai-context/        coding, React and hosting standards
  documentation/     this file and other reference docs
```

- **Branches:** `main` plus short-lived branches named `<area>/<short-name>`, with PRs into `main`.
- **Specs per area:** every feature is documented with a Spec Kit spec in the specs folder of the area that owns it. One Spec Kit install at the root serves all of them.
- **Ownership:** a `CODEOWNERS` file assigns each app folder to a person, so PRs touching it ask them to review.
- **CI by path:** a change under `apps/conference/` builds and tests only Conference, while a change under `shared/` runs everything.
- **Deploys per app:** each API has its own migrate tag (`<app>-migrate-*`) and its own Render deploy hook.

## Deployments

Every piece still deploys on its own. Each service watches a folder on `main` instead of its own branch, and migrations run only from a tag.

| Deployable | Triggered by | How |
| --- | --- | --- |
| UI (Cloudflare) | Changes in `web/` or `packages/` | Workers Builds with root directory `web/` and build watch paths `web/`, `packages/` |
| Each app API (Render) | Changes in `apps/<app>/` or `shared/` | Render root directory and build filters, or auto-deploy off plus a deploy hook called from CI |
| Identity API (Render) | Changes in `identity/` or `shared/` | Same as app APIs |
| DB migrations, per app | A pushed tag, e.g. `conference-migrate-v12` | One GitHub Actions workflow per app: apply the idempotent script, then trigger that API's deploy |

- A UI-only change redeploys only the web app; a Conference backend change redeploys only the Conference API.
- A change under `shared/` rebuilds every API that uses it.
- Migrations keep the old order: the tag applies the migration first, then deploys the API, so the API never runs ahead of its schema.
- **Optional staging:** merges to `main` deploy to staging services on a Neon branch, and a release tag per app (e.g. `conference-v1.4`) promotes to production. This costs extra services, so start with production plus Cloudflare preview URLs for PRs.

## Migration from ARBCApps

Conference Ask Us moves first, because it is the most complete .NET app and its auth becomes the identity API. The checklist for each step, and work parked for later, is in [todo.md](todo.md).

1. ~~Create the fresh repo with the layout above, the standards files and Spec Kit.~~ Done (PRs #1–#3).
2. ~~Copy Conference Ask Us from `conf-askusdotnet2026` into `apps/conference/` with its tests and migrations, and add its CI workflow.~~ Done (`apps/conference/specs/001-move-to-hub/`). Until cutover (planned with step 5), the hub's Conference runs as a separate service next to the old one, on a Neon branch of production and its own R2 bucket. That service was set up on 2026-12-26 and is for testing only.
3. ~~Move repeated code (`Result`, audit, validation behavior, startup checks) into `shared/`.~~ Done ([spec](../shared/specs/001-common-libraries/spec.md)); released to the testing service on 2026-12-31.
4. ~~Pull its auth (users, refresh tokens, reset codes) out into `identity/`, and make Conference validate tokens instead of issuing them.~~ Done ([spec](../identity/specs/001-identity-api/spec.md)). Identity has its own testing service, and the hub's Conference accepts its tokens there since 2027-01-02.
5. Scaffold `web/` with the shell, login and launcher, then the Conference pages.
6. Bring in the other apps one at a time, each as its own folder. Hymns is rewritten in React, and its bulletin feature becomes a separate Bulletin app. Finance (one Angular component today) is rebuilt in React.
7. Keep the old ARBCApps repo read-only until every app runs from the hub.

The Conference database tables are already in Neon. Moving users to identity is a one-time copy that keeps user IDs and password hashes. Step 4 built it and rehearsed it on the testing database; the real users move at cutover in step 5, with the steps in [account-move.md](../identity/specs/001-identity-api/contracts/account-move.md#at-cutover-step-5).

## Sermons app (mobile pilot)

The first new app is a sermon library that members listen to on their phones. It starts mobile-first and joins the hub once it proves itself.

- **Must-haves:** stream long sermons, keep playing with the screen locked, lock-screen controls with title and artwork, and offline downloads.
- **Proposed stack:** an Expo (React Native) app that reuses `packages/` (models, API client, hooks) from the web app, with Expo's own `expo-audio` for background playback and lock-screen controls. Its web version later becomes `apps/sermons` in the React hub, with the same identity login and a .NET Sermons API.
- **Fallback:** wrap the React web version in Capacitor with a native audio plugin, if Expo struggles.
- **Audio storage:** Cloudflare R2 with its CDN in front, not Neon and not served through Render. The API stores only sermon details and file URLs.

Decide with a 1–2 day spike before writing real features:

- [ ] Stream a 1-hour sermon and keep playing with the screen locked on a real iPhone and a real Android phone
- [ ] Lock-screen controls show title and artwork; pause, resume and seek work from there
- [ ] Download a sermon and play it in airplane mode
- [ ] Note any plugin bugs or missing features found along the way

Passes → build on Expo. Struggles on any of the first three → try the Capacitor fallback before building more.

Considered, not chosen: Flutter. It shares no code with the React hub, its web output renders to a canvas, and Dart would be new to the whole team.

## Open questions

- [ ] Which apps join the hub after Conference Ask Us?
- [ ] Do any other apps share data beyond users?
- [x] Are users the same people across apps, or separate groups such as church members, conference guests and finance staff? Decided 2026-12-31: the same people, with one account each and a role per app.
- [ ] Which apps need guests without accounts, beyond Conference's question form?
- [ ] One API per app from day one, or several small apps in one API process to save Render cold starts?
- [ ] Generate `packages/models` and a typed API client from each .NET API's OpenAPI description (openapi-typescript + openapi-fetch) instead of writing them by hand? A C# DTO change would then surface as a TypeScript error. Evaluate when the Conference pages are built; both are new packages and need approval.
- [ ] Bulletin lists hymns for a service: should it call the Hymns API and store hymn IDs, or keep its own copy of each hymn's title and number when a bulletin is made?
