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
| Front end | Angular 22 single-page app | Hymns already runs on Angular 22, the standards exist, and an opinionated framework keeps a mixed-skill team consistent |
| Loading apps | Lazy-loaded routes inside one Angular app | Far less setup than microfrontends for a team of 3 |
| Back end | .NET, one API per app + one identity API | Keeps the Clean Architecture + CQRS layout already in use |
| Rejected | React, Next.js, microfrontends | React means rewriting Hymns (~38 components) for no new features; Next.js adds a second server next to .NET; microfrontends solve a many-team problem |
| Team | 3 developers, one repo | Folder ownership; UI, each API and migrations still deploy separately |

## Architecture

```
            Angular web app · Netlify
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

One Angular 22 app following `ai-context/angular-standards.md`: standalone components, signals, OnPush, Angular Material. Each app is a lazy-loaded route whose code downloads only when someone first opens it.

```ts
{ path: 'conference', loadChildren: () => import('./apps/conference/conference.routes') }
// /conference/** loads the conference bundle on first visit only
```

- **Shell** (`web/src/app/shell`): login, the launcher page, the top bar, and routing to each app.
- **Apps** (`web/src/app/apps/<app>`): one folder per app with its own routes, pages, components and services. It follows the feature-folder layout in the standards.
- **Shared** (`web/src/app/shared`, `web/src/app/core`): the auth interceptor, the `ProblemDetails` error interceptor, guards, the Material theme and reusable components.
- **Rule:** apps never import from other apps. Anything two apps need moves to `shared/` or `core/`. This keeps each app liftable into a microfrontend later without a rewrite.
- **Auth in the browser:** `core/` holds the access token, and one interceptor sends it to every API and handles refresh.
- **Hosting:** a static build on one Netlify site, with a SPA fallback redirect so deep links work.
- **Team:** the Vue developer maps to Angular templates and signals easily. AI-assisted work stays on track through `ai-context/` standards and `CODEOWNERS` review.

### Microfrontends: not yet

One Angular app with lazy-loaded apps for now. Angular has the most mature microfrontend tooling (`@angular-architects/native-federation`), but its costs outweigh the gains for a team of 3.

| Microfrontends would cost | Microfrontends would gain |
| --- | --- |
| Every app upgrades Angular in lockstep, about every 6 months, across separate builds | Each app deploys on its own schedule |
| Several dev servers, Netlify sites, and version and URL wiring | A broken build in one app doesn't block the others |
| Auth service, interceptors and theme must be shared carefully, or login state breaks | Teams work without waiting on each other |

- **Enforce boundaries now:** a lint rule fails the build if one app imports another. Options are ESLint `no-restricted-imports`, or the Nx module-boundary rule (a new package, to be approved first).
- **Switch when:** an app needs its own deploy schedule, or the team grows enough that people block each other's releases. Each app folder then becomes a Native Federation remote without a rewrite.
- **Not a reason to switch:** running apps on different Angular versions. Upgrade the app instead; Finance on 19 has only one component.

## Back end

A central identity API issues tokens, and every app API only checks them. That gives one login without the apps sharing tables.

- **Identity API:** sign-in, refresh tokens, lockout, password reset and user management. The Conference Ask Us auth feature (rotating refresh tokens, lockout, admin-only signup, reset codes) is the starting point.
- **Signing:** identity signs tokens with a private key, and app APIs validate with the public key (RS256). No app holds a secret that could mint tokens.
- **Roles per app:** a user can be Host in Conference and Admin in another app. The token carries roles per app, and each app enforces its own.
- **App APIs:** each keeps the Clean Architecture layout of Domain, Application, Infrastructure and Api, with MediatR, FluentValidation, EF Core on Npgsql and the Result pattern.
- **Shared libraries:** code repeated across APIs moves into shared projects, such as `Result`/`Error`, JWT validation setup, the audit interceptor, the validation behavior and common startup checks.
- **Guests:** an app can still expose anonymous endpoints, like Conference's guest question form.

## Data and hosting

Neon for data, Render for the APIs, Netlify for the Angular app, Cloudflare R2 for files.

| Part | Platform | Hub-specific notes |
| --- | --- | --- |
| Database | Neon (PostgreSQL) | One project; a database or schema set per app, plus one for identity. Apps never read each other's tables. |
| Identity API | Render (Docker) | Its own service; every login depends on it. |
| App APIs | Render (Docker) | One service per app, or one shared host (open question). On the free tier each service sleeps and cold-starts on its own. |
| Web app | Netlify | One static site; CORS on every API allows only its origin. |
| Files and audio | Cloudflare R2 + CDN | Uploads, images and sermon audio. APIs store only file details and URLs; files never pass through Render. Already in use for one app. |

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
    src/app/shell/       login, launcher, routing
    src/app/apps/<app>/  one folder per app
    src/app/core/        interceptors, guards, auth state
    src/app/shared/      reusable components, theme
  specs/             hub-wide features that span several areas
  .github/workflows/ CI + migrate workflows per API, filtered by path
  ai-context/        coding, Angular and hosting standards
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
| UI (Netlify) | Changes in `web/` | Base directory `web/` and an ignore-build check that skips builds when `web/` didn't change |
| Each app API (Render) | Changes in `apps/<app>/` or `shared/` | Render root directory and build filters, or auto-deploy off plus a deploy hook called from CI |
| Identity API (Render) | Changes in `identity/` or `shared/` | Same as app APIs |
| DB migrations, per app | A pushed tag, e.g. `conference-migrate-v12` | One GitHub Actions workflow per app: apply the idempotent script, then trigger that API's deploy |

- A UI-only change redeploys only Netlify; a Conference backend change redeploys only the Conference API.
- A change under `shared/` rebuilds every API that uses it.
- Migrations keep the old order: the tag applies the migration first, then deploys the API, so the API never runs ahead of its schema.
- **Optional staging:** merges to `main` deploy to staging services on a Neon branch, and a release tag per app (e.g. `conference-v1.4`) promotes to production. This costs extra services, so start with production plus Netlify PR previews.

## Migration from ARBCApps

Conference Ask Us moves first, because it is the most complete .NET app and its auth becomes the identity API.

1. ~~Create the fresh repo with the layout above, the standards files and Spec Kit.~~ Done (PRs #1–#3).
2. Copy Conference Ask Us from `conf-askusdotnet2026` into `apps/conference/` with its tests and migrations, and add its CI workflow.
3. Move repeated code (`Result`, audit, validation behavior) into `shared/`.
4. Pull its auth (users, refresh tokens, reset codes) out into `identity/`, and make Conference validate tokens instead of issuing them.
5. Scaffold `web/` with the shell, login and launcher, then the Conference pages.
6. Port the other apps one at a time from their branches (Hymns, Finance and the rest), each as its own folder.
7. Keep the old ARBCApps repo read-only until every app runs from the hub.

The Conference database tables are already in Neon. Moving users to identity means a data migration, which needs its own plan before step 4.

## Sermons app (mobile pilot)

The first new app is a sermon library that members listen to on their phones. It starts mobile-first and joins the hub once it proves itself.

- **Must-haves:** stream long sermons, keep playing with the screen locked, lock-screen controls with title and artwork, and offline downloads.
- **Proposed stack:** Angular + Capacitor with a native audio plugin. The same Angular code later becomes `apps/sermons` in the hub, with the same identity login and a .NET Sermons API.
- **Fallback:** React Native with Expo, whose own `expo-audio` covers background playback and lock-screen controls. The cost is a second front-end stack and an Angular rebuild for the hub's web version.
- **Audio storage:** Cloudflare R2 with its CDN in front, not Neon and not served through Render. The API stores only sermon details and file URLs.

Decide with a 1–2 day spike before writing real features:

- [ ] Stream a 1-hour sermon and keep playing with the screen locked on a real iPhone and a real Android phone
- [ ] Lock-screen controls show title and artwork; pause, resume and seek work from there
- [ ] Download a sermon and play it in airplane mode
- [ ] Note any plugin bugs or missing features found along the way

Passes → Capacitor. Struggles on any of the first three → switch to Expo before building more.

Considered, not chosen: Flutter. It shares no code with the Angular hub, its web output renders to a canvas, and Dart would be new to the whole team.

## Open questions

- [ ] Which apps join the hub after Conference Ask Us?
- [ ] Do any apps share data beyond users (for example, Hymns used in a Conference program)?
- [ ] Are users the same people across apps, or separate groups such as church members, conference guests and finance staff?
- [ ] Which apps need guests without accounts, beyond Conference's question form?
- [ ] One API per app from day one, or several small apps in one API process to save Render cold starts?
- [ ] Move Hymns as is, or refactor it onto the hub shell and shared auth during the move?
- [ ] Finance is on Angular 19 with 1 component: upgrade it to 22 or restart it in the hub?
