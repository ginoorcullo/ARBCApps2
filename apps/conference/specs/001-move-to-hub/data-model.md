# Data Model: Move Conference Ask Us into the hub

**Feature**: [spec.md](spec.md) | **Plan**: [plan.md](plan.md) | **Date**: 2026-12-16

This feature adds **no** entities, fields, tables or migrations (FR-004). This file records what
already exists, so the move can be checked against it, and the few names that change in code
only.

## Database (PostgreSQL, Neon)

The schemas and tables are unchanged. Conference owns three schemas:

| Schema | Tables | Holds |
| --- | --- | --- |
| `reference` | `Access`, `QuestionStatus` | Seeded lookup rows: access levels (roles) and question statuses |
| `users` | `User`, `UserDetails`, `RefreshToken`, `PasswordResetCode` | Accounts and roles, sign-in sessions, reset codes |
| `question` | `QuestionPool`, `QuestionQueue`, `QueueState` | Guest questions (`AskedBy`, `OtherDetails` with `Church`), the queue and its version, the display switch |

Plus EF Core's history table, `public."__EFMigrationsHistory"`, which the context does not
customise.

### Recorded migrations (must stay identical, FR-009)

| # | MigrationId |
| --- | --- |
| 1 | `20261105152803_InitialCreate` |
| 2 | `20261105153022_AddUsers` |
| 3 | `20261105153148_AddQuestionPool` |
| 4 | `20261105153331_AddQuestionQueue` |
| 5 | `20261115153256_AddAuthentication` |
| 6 | `20261115214259_AddPasswordResetCodes` |
| 7 | `20261116222934_AddQueueState` |
| 8 | `20261128042508_AddQuestionOtherDetails` |
| 9 | `20261130001110_AddCoHostAndSpeakerAccess` |

The hub keeps these nine files under `Conference.Infrastructure/Persistence/Migrations/` with
the same IDs and the same `Up`/`Down` bodies. Only their `namespace` and the
`[DbContext(typeof(...))]` attribute change.

### Names that change in code only

| Old | New | Effect on the database |
| --- | --- | --- |
| `ConferenceAskUsDbContext` | `ConferenceDbContext` | None: the history table stores no context name |
| `ConferenceAskUsDbContextModelSnapshot` | `ConferenceDbContextModelSnapshot` | None: the snapshot is code only |
| `ConferenceAskUs.Infrastructure` (migrations assembly) | `Conference.Infrastructure` | None: the assembly name is not stored |

Check: the idempotent script from the hub is identical to the old repository's (quickstart
step 3).

### The branch copy (new service only)

- `conference-hub`: a Neon branch of the production branch. It has the same schemas, rows and
  history as production at the moment it was created.
- Right after creating (or resetting) it, and before the new service uses it, guest personal data
  on the **branch** is blanked and copied sessions and reset codes are deleted (research R6, R8;
  FR-021). The statements below are run in Neon's SQL editor with the **branch** selected, never
  on production:

  ```sql
  UPDATE question."QuestionPool"
  SET "AskedBy" = NULL,
      "OtherDetails" = "OtherDetails" - 'Church'
  WHERE "AskedBy" IS NOT NULL OR "OtherDetails" ? 'Church';

  DELETE FROM users."RefreshToken";
  DELETE FROM users."PasswordResetCode";
  ```

  Checked in the migrations at `00cd52c` on 2026-12-24: `AskedBy` is nullable
  (`AddQuestionPool`), `OtherDetails` is `jsonb` (`AddQuestionOtherDetails`), its check constraints
  still hold without the `Church` key, and no table has a foreign key to the two emptied tables.

## File storage (Cloudflare R2)

Presentations are **not** in the database. Each bucket holds, at its root:

| Key | Holds |
| --- | --- |
| `manifests/<presentationId>.json` | A presentation's details and page list |
| `presentations/<presentationId>/pages/<n>` | One page picture |
| `uploads/<uploadId>/pages/<n>` | Pages of an upload in progress. A lifecycle rule on the bucket deletes leftovers after 1 day |
| `screen.json` | What the presentation screen shows now |

| Bucket | Used by | Reachable from the hub |
| --- | --- | --- |
| Production bucket (unchanged) | Old service | No: its keys are never stored in the hub |
| `conference-hub` (new, starts empty) | New service | Yes, through a token limited to this bucket |

## State transitions

None change. The question lifecycle (pool → queued → done / rejected, send back), the queue
order version and the presentation upload lifecycle carry over exactly as specified in the old
repository's features 005, 008, 016 and 018.
