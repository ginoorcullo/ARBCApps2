# Contract: Workflows

**Feature**: [../spec.md](../spec.md) (FR-043) | Research R15

## Files

| File | Change |
| --- | --- |
| `.github/scripts/detect-changes.sh` | New. Decides from the changed files whether a workflow's jobs run. Used by all three CI workflows |
| `identity-ci.yml` | New |
| `release-api.yml` | New, reusable: check the tag, apply the migrations, deploy, wait until the commit is live |
| `identity-migrate.yml` | New: calls `release-api.yml` for tags `identity-migrate-*`, environment `identity-hub` |
| `conference-migrate.yml` | Becomes a short caller of `release-api.yml`. Same tag, environment and steps |
| `conference-ci.yml`, `shared-ci.yml` | Use the detection script. **Job names don't change** |

## When Identity CI runs

For changes in `identity/`, `shared/`, `global.json`, `.dockerignore`, `ARBCApps2.sln`, `.github/workflows/identity-*.yml` or
`.github/scripts/`. Files in `identity/specs/` count too, as they do for Conference.

## Checks

| Job | Required on `main` |
| --- | --- |
| `Identity – detect changes` | Yes |
| `Identity – build and test` | Yes |
| `Identity – API container` | Yes |
| `Identity – migration script` | No. Uploads `identity-migration-script` for review |

The owner adds the three required checks to the ruleset **after** the pull request with the workflow is merged. Earlier, they
would block every other open pull request.

## Releasing

| Tag | Releases |
| --- | --- |
| `identity-migrate-<date>` | Identity only |
| `conference-migrate-<date>` | Conference only |

A tag must point to a commit on `main`. The database changes come first, then the deploy, and the run succeeds only when
`/health` reports the tagged commit.

When a release changes both, **identity goes first**: Conference can't accept a token that identity doesn't make yet.
