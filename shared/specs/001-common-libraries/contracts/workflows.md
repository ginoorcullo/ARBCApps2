# Contract: shared workflow

**Feature**: [../spec.md](../spec.md) (FR-013) | Research [R8](../research.md)

Names other settings depend on. Renaming one means updating the branch ruleset and this file.

## `shared-ci.yml`: Shared CI

**Triggers**: `pull_request` to `main`, `push` to `main`. No workflow-level `paths` filter, no `workflow_dispatch`, no
`pull_request_target`.
**Permissions**: `contents: read`. **Secrets**: none.
**Concurrency**: one group per PR (a newer push cancels the older run); push runs never cancel.

| Job id | Job name (status check) | Runs when | Does |
| --- | --- | --- | --- |
| `changes` | `Shared – detect changes` | Always | Outputs `shared=true` if the diff touches `shared/**`, `global.json`, `ARBCApps2.sln`, `.github/workflows/shared-*.yml` or `.github/scripts/**` |
| `build-and-test` | `Shared – build and test` | `shared == 'true'` | Restore and build `shared/shared.slnf` (Release), run `Shared.UnitTests`, test summary, artifact `shared-test-results`. No Docker |

**Diff base**: the same rules as Conference CI
([its contract](../../../../apps/conference/specs/001-move-to-hub/contracts/workflows.md)). If the base is missing, treat it as
changed.

## Required checks on `main`

| Check | Today | After this feature |
| --- | --- | --- |
| `Conference – detect changes` | Required | Required |
| `Conference – build and test` | Required | Required |
| `Conference – API container` | Required | Required |
| `Shared – detect changes` | — | Required |
| `Shared – build and test` | — | Required |

The owner adds the two new checks **after** the PR is merged: a required check that `main` doesn't have yet would block every
other open PR. A job skipped by `if:` counts as passed, so PRs that don't touch `shared/` aren't blocked.

## Unchanged

- `conference-ci.yml` already runs for `shared/**` and caches packages by `shared/**/*.csproj`.
- `conference-migrate.yml` restores `conference.slnf`, which now includes the shared projects.
