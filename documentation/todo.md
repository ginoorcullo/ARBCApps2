# To-Do

What we are doing now, what comes next, and what is parked for later.

- The migration steps and the reasons behind them are in [architecture.md](architecture.md#migration-from-arbcapps). This file is the checklist.
- Tick an item in the same PR that finishes it. Once a step is done, shorten it to one line that links its spec.
- Details of a feature belong in its spec folder, not here.
- **This repo is public.** No secrets, personal data or production details in this file.

Last reviewed: 2027-01-02.

## Where we are

| Step | What | Status |
| --- | --- | --- |
| 1 | Fresh repo, standards, Spec Kit | Done |
| 2 | Conference back end in `apps/conference/` | Done ([spec](../apps/conference/specs/001-move-to-hub/spec.md)); runs for testing only |
| 3 | Shared libraries in `shared/` | Done ([spec](../shared/specs/001-common-libraries/spec.md)); released to the testing service on 2026-12-31 |
| 4 | Sign-in moves to `identity/` | Done ([spec](../identity/specs/001-identity-api/spec.md)); identity and Conference run with it for testing since 2027-01-02 |
| 5 | Web app, Conference pages, cutover | **Next** |
| 6 | Other apps, one at a time | Not started |
| 7 | Retire the old ARBCApps repo | Not started |

## Step 5: web app, Conference pages and cutover

- [ ] Scaffold `web/` and `packages/`, with the ESLint boundary rule, `ignore-scripts` and Dependabot
- [ ] Shell: login, launcher and top bar
- [ ] When renewing a sign-in gets no answer, try again, and sign the person out only after a 401. On Render's free plan identity falls asleep after 15 minutes without traffic, which is as long as an access token lasts.
- [ ] Decide on a limit on sign-in attempts per address. Today an account locks after five wrong passwords, but nothing stops someone from trying many accounts.
- [ ] Cloudflare hosting with preview URLs, and the web app's address in each API's CORS list
- [ ] Decide whether to generate the TypeScript types and API client from OpenAPI
- [ ] Go through the old repo's pending to-do list and bring over what still applies
- [ ] Conference pages in React
- [ ] Cutover: point the hub at production data, move users to the new pages, retire the old service and its web app
  - Move the real accounts with the steps in [account-move.md](../identity/specs/001-identity-api/contracts/account-move.md#at-cutover-step-5), into an **empty** identity database: the move skips accounts that are already there, so rehearsed ones would keep old passwords and roles.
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
- [ ] From 2027-01-09: check the used hours on Render's billing page. All free services together get 750 hours a month, and there are three now.
- [ ] Let apps read identity's public keys from an address (JWKS) instead of a setting, once there are more than three or four apps
- [ ] Update `actions/cache@v4` and `actions/upload-artifact@v4` in the workflows to versions that don't run on the deprecated Node 20
