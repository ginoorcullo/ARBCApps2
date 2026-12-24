# workflows

CI and migration workflows, one set per deployable. Each app's CI checks which files changed and skips its jobs when
none of them affect that app.

| Workflow | Runs on | Does |
| --- | --- | --- |
| `conference-ci.yml` | Every PR to `main`, and pushes to `main` | Builds and tests Conference, checks its container image, and uploads the `migration-script` artifact. The jobs are skipped unless `apps/conference/`, `shared/` or a shared build file changed |
| `conference-migrate.yml` | Tags `conference-migrate-*` | Applies Conference's migrations to Neon, then deploys its API on Render. Uses the GitHub environment `conference-hub` |

Required checks on `main`: `Conference – detect changes`, `Conference – build and test` and
`Conference – API container`. Renaming one of these jobs means updating the branch ruleset too.

Use a job-level `if:` rather than a workflow-level `paths:` filter for required checks: a skipped job counts as
passed, but a workflow skipped by its paths leaves the check pending and blocks the PR.

Still to come: web (`web/`, `packages/`), identity, and a CI and migrate workflow for each new app.

See `ai-context/hosting.md`.
