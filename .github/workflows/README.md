# workflows

CI and migration workflows, one set per deployable, plus one CI for the shared .NET libraries. Each CI checks which files
changed and skips its jobs when none of them affect its code.

| Workflow | Runs on | Does |
| --- | --- | --- |
| `conference-ci.yml` | Every PR to `main`, and pushes to `main` | Builds and tests Conference, checks its container image, and uploads the `migration-script` artifact. The jobs are skipped unless `apps/conference/`, `shared/` or a shared build file changed |
| `conference-migrate.yml` | Tags `conference-migrate-*` | Releases Conference: applies its migrations to Neon, then deploys its API on Render. Uses the GitHub environment `conference-hub` |
| `identity-ci.yml` | Every PR to `main`, and pushes to `main` | Builds and tests the identity service, checks its container image, and uploads the `identity-migration-script` artifact. The jobs are skipped unless `identity/`, `shared/` or a shared build file changed |
| `identity-migrate.yml` | Tags `identity-migrate-*` | Releases identity in the same way. Uses the GitHub environment `identity-hub` |
| `release-api.yml` | Only when one of the two migrate workflows calls it | The release steps: check the tag and the settings, apply the migrations, deploy, and wait until `/health` reports the tagged commit |
| `shared-ci.yml` | Every PR to `main`, and pushes to `main` | Builds the shared .NET libraries and runs their tests (no Docker). The jobs are skipped unless `shared/` or a shared build file changed. Each API's own CI runs for `shared/` changes too |

Required checks on `main`: `detect changes`, `build and test` and `API container` of both `Conference –` and `Identity –`, and
`Shared – detect changes` and `Shared – build and test`. Renaming one of these jobs means updating the branch ruleset too. Add a
new workflow's checks to the ruleset only after the PR that adds it is merged; before that, they would block every other open PR.

Use a job-level `if:` rather than a workflow-level `paths:` filter for required checks: a skipped job counts as
passed, but a workflow skipped by its paths leaves the check pending and blocks the PR.

The "detect changes" job of every CI workflow calls [detect-changes.sh](../scripts/detect-changes.sh) with its own list of
paths, and the other jobs run only when a changed file matches one. Quote each path in the workflow. When there is nothing to
compare with, such as on a new branch, everything runs. Shared CI runs the script's tests; to run them yourself, on Windows in
Git Bash:

```bash
bash .github/scripts/detect-changes.tests.sh
```

## Releasing an API

A tag on a commit of `main` releases one API, and nothing else does. The steps are in `release-api.yml`, so a fix there reaches
every API. Each API has its own short workflow with its tag, its GitHub environment and its paths. How to release is in the README
of [Conference](../../apps/conference/README.md#deploy) and of [identity](../../identity/README.md#release).

For a new app, copy `identity-migrate.yml` and change the tag, the concurrency group and the values under `with`. Create its GitHub
environment before pushing the first tag, and limit it to that tag. Otherwise GitHub creates it by itself, without the limit.

No pull request runs these workflows, so check a change to them with `actionlint` first, in PowerShell:

```powershell
docker run --rm -v "${PWD}:/repo:ro" -w /repo rhysd/actionlint:1.7.7
```

It reports one known note, about `$TEST_FILTER` in `conference-ci.yml`, which has no quotes on purpose.

Still to come: web (`web/`, `packages/`), and a CI and migrate workflow for each new app.

See `ai-context/hosting.md`.
