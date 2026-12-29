# To-Do

What we are doing now, what comes next, and what is parked for later.

- The migration steps and the reasons behind them are in [architecture.md](architecture.md#migration-from-arbcapps). This file is the checklist.
- Tick an item in the same PR that finishes it. Once a step is done, shorten it to one line that links its spec.
- Details of a feature belong in its spec folder, not here.
- **This repo is public.** No secrets, personal data or production details in this file.

Last reviewed: 2026-12-29.

## Where we are

| Step | What | Status |
| --- | --- | --- |
| 1 | Fresh repo, standards, Spec Kit | Done |
| 2 | Conference back end in `apps/conference/` | Done ([spec](../apps/conference/specs/001-move-to-hub/spec.md)); runs for testing only |
| 3 | Shared libraries in `shared/` | Code done ([spec](../shared/specs/001-common-libraries/spec.md)); **release to the testing service is next** |
| 4 | Sign-in moves to `identity/` | Not started |
| 5 | Web app, Conference pages, cutover | Not started |
| 6 | Other apps, one at a time | Not started |
| 7 | Retire the old ARBCApps repo | Not started |

## Step 3: shared libraries (now)

Move the code every API needs out of Conference, with no change in behavior.

- [x] Write the spec, plan and tasks in `shared/specs/001-common-libraries/`
- [x] `Shared.Domain`: `Result`, `Error`, `ErrorType`, `AuditableEntity`, `SystemIdentity` (no packages)
- [x] `Shared.Application`: `ValidationBehavior`, and `IAuditUser`, so the audit step needs only the user's ID
- [x] `Shared.Infrastructure`: `AuditInterceptor`, the audit column mapping, the connection string check
- [x] `Shared.Api`: error-to-`ProblemDetails` mapping, `PORT` handling, forwarded headers, CORS options
- [x] Add the new projects to `ARBCApps2.sln`, `conference.slnf`, the Conference `Dockerfile` and `.dockerignore`
- [x] Give the shared code its own tests and CI workflow (`shared-ci.yml`)
- [x] Check: all Conference tests pass, no new migration is needed, the container image builds
- [ ] After the merge: add the two `Shared –` checks to the required checks in the "Protect main" ruleset
- [ ] Release to the testing service with a `conference-migrate-*` tag and run `Test-Walkthrough.ps1`

JWT validation moves in step 4, not here: Conference still checks tokens with a shared secret (HS256), and step 4 replaces that with identity's public key (RS256).

## Right after step 3

- [ ] Routine maintenance: redeploy the old Conference API from its latest commit, so its image is rebuilt on the current .NET base image. A restart doesn't rebuild it.

## Step 4: identity

Decide first:

- [ ] Are users the same people across all apps, or separate groups? This shapes the user and role design.
- [ ] How do existing Conference users move to identity? This data migration needs its own plan.

Then build:

- [ ] Write the spec, plan and tasks in `identity/specs/`
- [ ] Identity API: sign-in, refresh tokens, lockout, password reset, user management, roles per app
- [ ] Sign tokens with a private key (RS256)
- [ ] Shared JWT validation setup in `shared/`; Conference only validates tokens and no longer issues them
- [ ] Clean up expired refresh tokens. Nothing removes them today, so the table keeps growing.
  - Delete only rows past their expiry date. Used tokens that haven't expired must stay: they are how a copied token is detected.
- [ ] CI and migrate workflows, Render service and database schema for identity

## Step 5: web app, Conference pages and cutover

- [ ] Scaffold `web/` and `packages/`, with the ESLint boundary rule, `ignore-scripts` and Dependabot
- [ ] Shell: login, launcher and top bar
- [ ] Cloudflare hosting with preview URLs, and the web app's address in each API's CORS list
- [ ] Decide whether to generate the TypeScript types and API client from OpenAPI
- [ ] Go through the old repo's pending to-do list and bring over what still applies
- [ ] Conference pages in React
- [ ] Cutover: point the hub at production data, move users to the new pages, retire the old service and its web app

## Step 6: other apps

Decide first:

- [ ] Which app comes next?
- [ ] One API per app, or small apps sharing one host to save cold starts?
- [ ] Which apps need guests without accounts?

Then, each with its own spec:

- [ ] Hymns, rewritten in React
- [ ] Bulletin, split out of Hymns. Decide whether it calls the Hymns API or keeps its own copy of each hymn's title and number.
- [ ] Finance, rebuilt in React
- [ ] Sermons, the mobile pilot. It starts with a 1–2 day spike; the checklist is in [architecture.md](architecture.md#sermons-app-mobile-pilot).

## Step 7: retire the old repo

- [ ] Make ARBCApps read-only once every app runs from the hub

## Later, not tied to a step

- [ ] Move the hub's database to its own Neon project. Today Conference uses a branch in the existing project.
- [ ] Copy the old Conference specs (001–019) into this repo. Check them for secrets and private details first, because the old repo is private.
- [ ] Register a custom domain with a subdomain for the web app, the APIs and media
- [ ] Update `actions/cache@v4` and `actions/upload-artifact@v4` in both Conference workflows to versions that don't run on the deprecated Node 20
