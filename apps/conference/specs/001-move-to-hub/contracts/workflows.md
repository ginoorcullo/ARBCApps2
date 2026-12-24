# Contract: Conference workflows

**Feature**: [../spec.md](../spec.md) (FR-010 to FR-013) | Research R11, R12

Names other settings depend on. Renaming one means updating the branch ruleset and this file.

## `conference-ci.yml`: Conference CI

**Triggers**: `pull_request` to `main`, `push` to `main`. No workflow-level `paths` filter,
no `workflow_dispatch`, no `pull_request_target`.
**Permissions**: `contents: read`. **Secrets**: none.
**Concurrency**: one group per PR (newer push cancels older run); push runs never cancel.

| Job id | Job name (status check) | Runs when | Does |
| --- | --- | --- | --- |
| `changes` | `Conference – detect changes` | Always | Outputs `conference=true` if the diff touches `apps/conference/**`, `shared/**`, `global.json`, `.dockerignore`, `ARBCApps2.sln`, `.github/workflows/conference-*.yml` or `.github/scripts/**` |
| `build-and-test` | `Conference – build and test` | `conference == 'true'` | Restore and build `apps/conference/conference.slnf` (Release), `has-pending-model-changes`, `Conference.UnitTests`, `Conference.IntegrationTests` (PRs: `TestCategory!=Slow`), test summary, `test-results` artifact |
| `api-container` | `Conference – API container` | `conference == 'true'` | Build the image, check non-root user, run with placeholder settings and `PORT=10000`, wait for `/health`, expect `/swagger/index.html` → 404 |
| `migration-script` | `Conference – migration script` | `conference == 'true'`, after `build-and-test` | `dotnet ef migrations script --idempotent` → artifact `migration-script` |

**Required checks** (branch ruleset on `main`): `Conference – detect changes`,
`Conference – build and test`, `Conference – API container`. A job skipped by `if:` reports
success, so PRs that don't touch Conference aren't blocked.

**Diff base**: on `pull_request`, the PR base commit; on `push`, `github.event.before`. If the
base is missing (a new branch, or a force push), treat it as changed and run everything.

## `conference-migrate.yml`: Conference migrate and deploy

**Trigger**: `push` of a tag matching `conference-migrate-*` (deleting a tag runs nothing).
**Concurrency**: group `conference-release`, never cancelled midway.
**Environment**: `conference-hub` for the jobs that use secrets
([configuration.md](configuration.md)).

| Job id | Job name | Does | Refuses (applies nothing) when |
| --- | --- | --- | --- |
| `migrate-database` | `Conference – migrate database` | Check the tag, check secrets, generate the idempotent script (artifact `applied-migration-script`), wait for Neon, `psql -v ON_ERROR_STOP=1` | The commit isn't on `main`; a secret or variable is missing |
| `deploy-api` | `Conference – deploy API` | After `migrate-database` succeeds: deploy hook with `ref=<commit>` (retry on 202, up to about 10 min), then wait up to 15 min for `X-App-Commit` = commit at `API_URL/health` | — |

Tag name example: `conference-migrate-2026-12-20`. Each tag is a permanent record of what was
migrated and deployed.

## Carried scripts

| File | From | Used by |
| --- | --- | --- |
| `.github/scripts/Write-TestSummary.ps1` | Old repo, unchanged | `build-and-test` |

The old `Get-UnreleasedChanges.ps1`, the Netlify publish/release workflows and the
`conf-live-*` marker tags are not carried over (research R12).
