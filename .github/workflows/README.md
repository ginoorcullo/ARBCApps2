# workflows

CI and migration workflows, one set per deployable, plus one CI for the shared .NET libraries. Each CI checks which files
changed and skips its jobs when none of them affect its code.

| Workflow | Runs on | Does |
| --- | --- | --- |
| `conference-ci.yml` | Every PR to `main`, and pushes to `main` | Builds and tests Conference, checks its container image, and uploads the `migration-script` artifact. The jobs are skipped unless `apps/conference/`, `shared/` or a shared build file changed |
| `conference-migrate.yml` | Tags `conference-migrate-*` | Applies Conference's migrations to Neon, then deploys its API on Render. Uses the GitHub environment `conference-hub` |
| `shared-ci.yml` | Every PR to `main`, and pushes to `main` | Builds the shared .NET libraries and runs their tests (no Docker). The jobs are skipped unless `shared/` or a shared build file changed. Each API's own CI runs for `shared/` changes too |

Required checks on `main`: `Conference – detect changes`, `Conference – build and test`, `Conference – API container`,
`Shared – detect changes` and `Shared – build and test`. Renaming one of these jobs means updating the branch ruleset too.
The owner adds the two `Shared –` checks to the ruleset after the PR that adds `shared-ci.yml` is merged; before that, they
would block every other open PR.

Use a job-level `if:` rather than a workflow-level `paths:` filter for required checks: a skipped job counts as
passed, but a workflow skipped by its paths leaves the check pending and blocks the PR.

Still to come: web (`web/`, `packages/`), identity, and a CI and migrate workflow for each new app.

See `ai-context/hosting.md`.
