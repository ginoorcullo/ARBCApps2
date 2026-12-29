# Quickstart: check that the common libraries work

**Feature**: [spec.md](spec.md) | Contracts: [shared-libraries.md](contracts/shared-libraries.md),
[workflows.md](contracts/workflows.md)

Run steps 1 to 5 before the merge and steps 6 to 8 after it. Commands are for PowerShell, from the repository root.

**You need**: .NET SDK 10.0.100 or later in the 10.0 band, `dotnet-ef`, and Docker running (steps 2 and 4).

## Baseline

Measured on `main` on 2026-12-29: the test counts at `3bd5693`, the build warnings and the migration script at `6c98934`.
Only the package fix (PR #15) lies between the two, and it changes no test.

| | Before | After the move |
| --- | --- | --- |
| `Conference.UnitTests` | 418 | 405 |
| `Conference.IntegrationTests` | 628 | 596 |
| `Shared.UnitTests` | — | 45 moved, plus the new ones |
| Total without the new tests | 1,046 | 1,046 |

Build warnings on `main`: none (`dotnet build apps/conference/conference.slnf -c Release --no-incremental`).

If anything else is merged into `main` before this feature, measure the counts again with
`dotnet test <project> --list-tests`.

## 1. Shared code works on its own (Story 3)

```powershell
dotnet test shared/shared.slnf
```

Expect: all pass, without Docker and without building any Conference project.

## 2. Conference behaves the same (Story 1)

```powershell
dotnet build apps/conference/conference.slnf -c Release
dotnet test apps/conference/tests/Conference.UnitTests -c Release --no-build
dotnet test apps/conference/tests/Conference.IntegrationTests -c Release --no-build
```

Expect: no warnings that `main` doesn't have, all tests pass, and the counts match the table. Then look through the test
changes and confirm that no assertion changed:

```powershell
git diff main -M -- apps/conference/tests shared/tests
```

## 3. The database doesn't change (Story 1)

```powershell
$ef = '--project', 'apps/conference/Conference.Infrastructure', '--startup-project', 'apps/conference/Conference.Api'
dotnet ef migrations has-pending-model-changes @ef
dotnet ef migrations script --idempotent @ef --output "$env:TEMP\after.sql"
```

Run the script command on `main` too, with `before.sql` as the output, then compare:

```powershell
git diff --no-index "$env:TEMP\before.sql" "$env:TEMP\after.sql"
```

Expect: "No changes have been made to the model since the last migration", and no difference.

## 4. The container still builds (Story 2)

```powershell
docker build -f apps/conference/Conference.Api/Dockerfile -t conference-api .
```

Expect: it builds. CI also starts it and checks `/health`.

## 5. Nothing is left behind (Stories 1 and 3)

```powershell
# 1. The old namespaces
git grep -nE "Conference\.Domain\.Common|Conference\.Application\.Behaviors|Conference\.Api\.(Cors|Hosting)\b" -- "*.cs"
# 2. A copy of a moved type, in any Conference project
$types = "Result|Error|ErrorType|AuditableEntity|SystemIdentity|ValidationBehavior|AuditInterceptor|AuditConfigurationExtensions|DatabaseOptions(Validator)?|ResultExtensions|ListenPort|ForwardedHeadersSetup|UiCorsOptions(Validator)?"
git grep -nE "(class|record|enum|interface) ($types)\b" -- "apps/conference/Conference.*/*.cs"
# 3. App wording in shared code
git grep -niE "conference|askus|guest|question|accesslevel" -- "shared/*.cs" "shared/*.csproj"
```

Expect: no matches for 1 and 2 (before the move, 2 finds 14 files). For 3, only the test that checks that no message contains
"askus".

No package or setting is added (FR-010, SC-007):

```powershell
$package = 'PackageReference Include=\S+ Version=\S+'
Compare-Object (git grep -hoE $package main -- "*.csproj" | Sort-Object -Unique) (git grep -hoE $package -- "*.csproj" | Sort-Object -Unique)
git diff main --stat -- "*appsettings*.json"
```

Expect: no output from either.

## 6. Checks on the pull request, then required checks (Story 2)

On the PR: both `Shared –` checks and all `Conference –` checks run and pass within 15 minutes.

After the merge, the owner opens **Settings → Rules → Rulesets → Protect main → Require status checks** and adds
`Shared – detect changes` and `Shared – build and test`.

On the next PR that touches neither `shared/` nor `apps/`: both `detect changes` jobs pass and the rest are skipped.

## 7. Release to the testing service (Story 2)

```powershell
git switch main; git pull
git tag conference-migrate-<date>
git push origin conference-migrate-<date>
```

Expect: the *Conference migrate and deploy* run succeeds, no migration is applied, and `/health` reports the tagged commit in
`X-App-Commit`.

## 8. Role walkthrough (Story 2)

```powershell
powershell -ExecutionPolicy Bypass -File apps/conference/tools/Test-Walkthrough.ps1 -Api <testing service address>
```

Expect: `RESULT: <n> OK, 0 failed`. Only run it on the testing service: it leaves test accounts and questions behind
([apps/conference/README.md](../../../apps/conference/README.md)).

**If something is wrong after the release**: tag the previous `main` commit the same way. The database didn't change, so the
older version runs as it is.
