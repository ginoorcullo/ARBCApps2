# To-Do

What we are doing now, what comes next, and what is parked for later.

- The migration steps and the reasons behind them are in [architecture.md](architecture.md#migration-from-arbcapps). This file is the checklist.
- Tick an item in the same PR that finishes it. Once a step is done, shorten it to one line that links its spec.
- Details of a feature belong in its spec folder, not here.
- **This repo is public.** No secrets, personal data or production details in this file.

Last reviewed: 2027-01-01.

## Where we are

| Step | What | Status |
| --- | --- | --- |
| 1 | Fresh repo, standards, Spec Kit | Done |
| 2 | Conference back end in `apps/conference/` | Done ([spec](../apps/conference/specs/001-move-to-hub/spec.md)); runs for testing only |
| 3 | Shared libraries in `shared/` | Done ([spec](../shared/specs/001-common-libraries/spec.md)); released to the testing service on 2026-12-31 |
| 4 | Sign-in moves to `identity/` | **In progress** ([spec](../identity/specs/001-identity-api/spec.md)) |
| 5 | Web app, Conference pages, cutover | Not started |
| 6 | Other apps, one at a time | Not started |
| 7 | Retire the old ARBCApps repo | Not started |

## Before step 4

- [x] Routine maintenance: redeploy the old Conference API from its latest commit, so its image is rebuilt on the current .NET base image. A restart doesn't rebuild it.

## Step 4: identity (now)

Decide first:

- [x] Are users the same people across all apps, or separate groups? The same people: one account each, with a role per app.
- [x] How do existing Conference users move to identity? One copy that keeps their IDs and passwords; everyone signs in again once. Rehearsed in this step, done for real at cutover.

Then build:

- [x] Write the spec, plan and tasks in `identity/specs/`
- [x] Identity API: sign-in, refresh tokens, lockout, password reset, user management, roles per app
- [x] Sign tokens with a private key (RS256)
- [ ] Shared JWT validation setup in `shared/`; Conference only validates tokens and no longer issues them. Today it checks them with a shared secret (HS256).
- [x] Clean up expired refresh tokens. In identity, each successful sign-in removes the ones that have run out.
  - Delete only rows past their expiry date. Used tokens that haven't expired must stay: they are how a copied token is detected.
- [ ] CI and migrate workflows, Render service and database schema for identity. The workflows and the setup scripts are ready; the hosting is not there yet.

## Step 5: web app, Conference pages and cutover

- [ ] Scaffold `web/` and `packages/`, with the ESLint boundary rule, `ignore-scripts` and Dependabot
- [ ] Shell: login, launcher and top bar
- [ ] Cloudflare hosting with preview URLs, and the web app's address in each API's CORS list
- [ ] Decide whether to generate the TypeScript types and API client from OpenAPI
- [ ] Go through the old repo's pending to-do list and bring over what still applies
- [ ] Conference pages in React
- [ ] Cutover: point the hub at production data, move users to the new pages, retire the old service and its web app
- [ ] After cutover: remove the five account tables that Conference no longer uses, and the `case_insensitive` collation. Write that migration by hand, because EF Core no longer knows them (see the migration `StopUsingUserTables`).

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
- [ ] Send password reset codes by email. Until then a hub admin hands the code over. Needs an email provider, and ideally the custom domain first.
- [ ] Update `actions/cache@v4` and `actions/upload-artifact@v4` in the workflows to versions that don't run on the deprecated Node 20
