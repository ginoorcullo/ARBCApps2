# Quickstart: validate the Conference move

**Feature**: [spec.md](spec.md) | **Plan**: [plan.md](plan.md)

Run these checks in order. Steps 1 to 5 need only a developer machine and a pull request.
Steps 6 to 10 need the hosted setup (owner). Each step names the requirement it proves.

## Prerequisites

- .NET SDK 10.0.100 or later in the 10.0 band (`global.json`), Docker running, PowerShell 7 or
  bash.
- A local clone of the old repository at `conf-askusdotnet2026` (`00cd52c`), and of the hub on
  the feature branch.
- `dotnet-ef` 10.0.4 (`dotnet tool install --global dotnet-ef --version 10.0.4`).
- For steps 6 to 10: owner access to Neon, Cloudflare (R2), Render and the hub's GitHub settings,
  plus `psql`.

## 1. Baseline from the old repository

```powershell
cd <old repo>
dotnet test ARBCApps.sln --list-tests | Select-String '^\s{4}' | Measure-Object   # test count
dotnet ef migrations script --idempotent --project lib/ConferenceAskUs.Infrastructure `
  --startup-project api/ConferenceAskUs.Api --output $env:TEMP/old-migrate.sql
```

Write down the test count (1,045 cases at `00cd52c`).

## 2. Build and test in the hub (FR-005 to FR-007, SC-001, SC-002)

```powershell
cd <hub>
dotnet build apps/conference/conference.slnf -c Release
dotnet test apps/conference/conference.slnf --list-tests | Select-String '^\s{4}' | Measure-Object
dotnet test apps/conference/tests/Conference.UnitTests          # no Docker needed
dotnet test apps/conference/tests/Conference.IntegrationTests   # Docker needed
```

Expected: no build errors, no new warnings compared with the old build, the **same test
count** as step 1 plus one (the fixture-namespace guard test, research R4), every test passes,
and nothing is `[Ignore]`d or `[Explicit]`.

Fixture scope: stop Docker, then run (`R2ObjectStorageTests` is left out because it starts its own MinIO container)
`dotnet test apps/conference/tests/Conference.IntegrationTests --filter "FullyQualifiedName~Conference.IntegrationTests.Infrastructure&FullyQualifiedName!~R2ObjectStorageTests"`.
It passes, which proves no container fixture covers those tests. SC-002: time a
fresh clone to a passing `UnitTests` run, following `apps/conference/README.md` only (target
under 30 minutes).

## 3. Same database history (FR-004, FR-009)

```powershell
dotnet ef migrations has-pending-model-changes --project apps/conference/Conference.Infrastructure `
  --startup-project apps/conference/Conference.Api
dotnet ef migrations script --idempotent --project apps/conference/Conference.Infrastructure `
  --startup-project apps/conference/Conference.Api --output $env:TEMP/hub-migrate.sql
git diff --no-index $env:TEMP/old-migrate.sql $env:TEMP/hub-migrate.sql
```

Expected: "No changes have been made to the model", and **no diff** between the two scripts.

## 4. Boundaries and secrets (FR-006, FR-008, SC-007)

- `dotnet sln ARBCApps2.sln list` shows the six Conference projects, and Visual Studio shows them
  under `apps/conference`. `conference.slnf` loads exactly those six.
- No `ProjectReference` in `apps/conference/` points outside `apps/conference/` (or into
  `shared/` once step 3 exists).
- Search the diff for secrets before committing: `git diff --cached` contains no `Password=`,
  `postgresql://`, `onrender.com/deploy`, `SigningKey": "` with a value, or R2 keys. Only
  `appsettings.json` placeholders (empty strings) appear.

## 5. Pull-request checks (FR-010 to FR-012, SC-004)

1. Open the feature PR. `Conference – detect changes` reports `conference=true`; `build and
   test`, `API container` and `migration script` run and pass within 15 minutes; the
   `migration-script` artifact matches step 3.
2. **After merge** (before that, `main` has no Conference workflow to run): the owner adds the
   three required checks from [contracts/workflows.md](contracts/workflows.md) to `main`'s ruleset.
3. Then open a PR from `main` that changes only a Markdown file outside `apps/conference/`: a
   real docs change, or a throwaway one closed without merging. Only `detect changes` runs; the
   other jobs show as skipped, and the skipped checks don't block merging.
4. Neither run shows any secret or hosted database connection in its log.

## 6. Hosted setup (owner, once)

Follow [contracts/configuration.md](contracts/configuration.md):

1. **Neon**: just before creating the branch, sign in to the old service with a team account
   (`POST /api/auth/login`) and keep the refresh token, unused and outside the repo, for step 9.
   Then create branch `conference-hub` from production, with auto-delete (expiration) **off**;
   reset the role's password **on the branch**. Check that production refuses the branch
   credentials: `psql` with the branch's user and new password against the **production** host
   must fail to authenticate.
2. **Neon**: run the clean-up statements on the branch ([data-model.md](data-model.md), FR-021).
   On the branch, `SELECT count(*) FROM question."QuestionPool" WHERE "AskedBy" IS NOT NULL OR
   "OtherDetails" ? 'Church'`, `SELECT count(*) FROM users."RefreshToken"` and `SELECT count(*) FROM
   users."PasswordResetCode"` all return 0. Production still has its rows. Repeat this after every
   "Reset from parent", with the Render service suspended until it is done.
3. **R2**: create bucket `conference-hub`, with a lifecycle rule that deletes objects under
   `uploads/` after 1 day, and an API token limited to the bucket (Object Read & Write).
   Check the token can't list the production bucket.
4. **Render**: new web service from the hub repo, Docker, Dockerfile
   `apps/conference/Conference.Api/Dockerfile`, context root, auto-deploy off, health check
   `/health`, the environment variables from the contract. Copy the deploy hook.
5. **GitHub**: environment `conference-hub` with tag rule `conference-migrate-*`, its two
   secrets and `API_URL`.

## 7. First migrate and deploy (FR-013, SC-003)

```sql
-- on the branch, before
SELECT count(*) FROM public."__EFMigrationsHistory";   -- expect 9
```

Push `conference-migrate-<date>` on the merged commit. Expected: the run applies the script
without errors, and the count is still **9** afterwards (0 changes). Render deploys that exact
commit, and `curl -sI $API_URL/health` shows `X-App-Commit: <full commit>`.

## 8. Walkthrough on the new service (FR-001 to FR-003, SC-005)

Use `apps/conference/Conference.Api/Conference.Api.http` (VS Code REST Client or Visual Studio)
against `API_URL`, signing in with existing team accounts from the copy:

| Role | Flow | Expected |
| --- | --- | --- |
| Guest | `POST /api/conference/questions` | 201; sixth quick repeat within a minute → 429 |
| CoHost | list pool, get one, queue, reject | 200s; `done` → 403 |
| Host | reorder queue, done, send back, switch display | 200s |
| Speaker | start upload, PUT pages, complete, show page, delete | 200s; object keys appear in `conference-hub` only |
| Admin | `GET /display`, list speakers, sign up an account | 200s |
| Any | change password, refresh, logout, `me` | As today |
| Old paths | `GET /api/questions` | 404 |

Live updates: connect any WebSocket client to
`wss://<API_URL host>/hubs/conference/questions?access_token=<CoHost token>`, send
`{"protocol":"json","version":1}` followed by the `0x1E` character, then submit a guest
question. A `QuestionsChanged` message arrives.

## 9. Isolation (FR-014 to FR-017)

- A token from the **old** service, sent to the new service's `/api/conference/auth/me`, gets
  401. A new-service token sent to the old `/api/auth/me` also gets 401.
- Refresh tokens too: send the refresh token saved in step 6.1 to the new
  `/api/conference/auth/refresh-token`, before its session expires. It gets 401. A token issued
  after the branch was created was never copied, so it would prove nothing.
- `curl -si -X OPTIONS $API_URL/api/conference/questions -H "Origin: https://arbc-askus.netlify.app" -H "Access-Control-Request-Method: POST"`
  returns no `Access-Control-Allow-Origin` header.
- The production bucket's object count and the production `__EFMigrationsHistory` count are the
  same as before step 6.

## 10. Old setup unchanged (FR-018, SC-006)

- The old repository has no new commits or tags from this work.
- `https://arbc-askus.netlify.app` works as before: submit a guest question, see it on the host
  screen, show the display.
- `apps/conference/README.md` records the source commit, where specs 001–019 live, and the
  parallel-period rule (FR-019, FR-020).
