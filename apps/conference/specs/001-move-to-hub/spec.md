# Feature Specification: Move Conference Ask Us into the hub

**Feature Branch**: `conference/move-to-hub`

**Created**: 2026-12-16

**Status**: Draft

**Input**: User description: "Move Conference Ask Us into the hub"

## Context

Conference Ask Us lets conference guests send questions to the speakers, and lets the hosts
sort them, queue them and show them on the venue screen. It runs in production today from the
`conf-askusdotnet2026` branch of the old ARBCApps repository: a back end, a web front end,
automated tests and the full history of database changes.

This feature is step 2 of the hub migration plan (`documentation/architecture.md`): the
Conference back end, its tests and its database change history move into `apps/conference/`,
with their own automated checks, and run as a **new service next to the old one**, on a copy of
the production data. It is a **move, not a rewrite**: the new service does everything the old
one does. The old service, its web front end and its repository setup stay exactly as they
are, and real users keep using them until the cutover.

Out of scope, each planned as a later feature:

- Moving repeated code into the hub's shared libraries (migration step 3).
- Moving sign-in and user accounts out of Conference into the hub's identity service (step 4).
- Rebuilding the Conference screens in the hub's React web app (step 5).
- **Cutover**: pointing the hub service at the production data, moving real users to the React
  screens, and retiring the old service and its web front end. Planned together with step 5.

## Clarifications

### Session 2026-12-16

- Q: Should the back end and the UI move in one spec? → A: No. This spec moves the back end
  only. The UI is rewritten in React in a later spec, after the identity service and the web
  shell exist.
- Q: Is switching production to the hub part of this feature? → A: First answered "yes", then
  replaced: the hub runs Conference as a **separate new service**, so the old repository's
  setup is not affected. The production switch moves to the cutover feature.
- Q: Which addresses does the hub's Conference back end use? → A: The hub's per-app addresses
  (for example `/api/conference/questions`). Only the future React screens call the new
  service, so no existing client depends on the old addresses.
- Q: Which data does the new service use? → A: Its own copy of the production database (a
  Neon branch). Production data is never touched by the new service or its migrate process.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Developers work on Conference from the hub (Priority: P1)

A developer clones the hub, opens Conference in `apps/conference/`, builds it and runs every
existing Conference test, without needing the old repository. The code follows the hub's
folder layout, naming and boundary rules, so it is ready for the later steps (shared
libraries, identity, React screens).

**Why this priority**: nothing else in the migration can start until Conference lives in the
hub. On its own it already gives the team one place to work.

**Independent Test**: on a fresh clone of the hub, build Conference and run its full test
suite; every test that passes in the old repository passes here.

**Acceptance Scenarios**:

1. **Given** a fresh clone of the hub, **When** a developer builds Conference, **Then** it
   builds with no errors and no new warnings compared with the old repository.
2. **Given** the moved Conference code, **When** its full test suite runs (including the
   database tests against a throwaway local database), **Then** every test passes and no test
   from the old repository is missing or disabled.
3. **Given** the moved code, **When** a reviewer checks it, **Then** it references no other
   app, contains no secrets, and is listed in the hub's solution under the Conference folder.
4. **Given** the moved database change history, **When** the team generates the full database
   change script, **Then** it describes exactly the schema production has today.

---

### User Story 2 - Every Conference change is checked automatically (Priority: P2)

When someone opens a pull request that touches `apps/conference/`, the hub automatically
builds Conference, runs its tests and produces the database change script for review. A
pull request that touches only another area does not run Conference's checks.

**Why this priority**: the hub only allows changes through reviewed pull requests with passing
checks. Without them, Conference changes would have to be merged unchecked.

**Independent Test**: open one pull request that changes a Conference file and one that changes
only an unrelated file; the first runs Conference's checks, the second does not. The second can
only be tried after this feature is merged, once the checks exist on `main`.

**Acceptance Scenarios**:

1. **Given** a pull request changing a file under `apps/conference/`, **When** it is opened,
   **Then** Conference is built, its tests run, and the result blocks merging on failure.
2. **Given** a pull request changing a file under `shared/`, **When** it is opened, **Then**
   Conference's checks also run.
3. **Given** a pull request touching only `web/` or another app, **When** it is opened,
   **Then** Conference's checks do not run.
4. **Given** any pull request run, **When** the checks finish, **Then** the database change
   script is available for review, and no hosted database was touched.

---

### User Story 3 - Conference runs from the hub as its own service (Priority: P3)

The Conference back end built from the hub runs as a new hosted service, next to the old one,
on its own copy of the production data. Its database changes are applied only by
Conference's own migrate trigger in the hub, and only to that copy. The team uses it to try
every Conference flow before the React screens are built on top of it, while real users keep
using the old service without noticing anything.

**Why this priority**: it proves the moved back end works when hosted, before any user depends
on it. It comes last because it depends on Stories 1 and 2.

**Independent Test**: against the new service, sign in as each role and run the main flows
(submit a guest question, queue and show it, switch the display, upload and show a
presentation page, receive live updates); all behave as on the old service. Then check that
the old service, its web front end and the production data are unchanged.

**Acceptance Scenarios**:

1. **Given** the new service is running, **When** a team member submits a guest question to
   it and opens the host screens' data, **Then** the question appears and live updates arrive.
2. **Given** the hub's migrate trigger runs for the first time, **When** it compares the change
   history with the copy of production data, **Then** it finds every change already applied
   and alters nothing.
3. **Given** the new service is running, **When** a real user uses the current Conference web
   front end, **Then** it still talks only to the old service, and nothing about it changed.
4. **Given** the new service is running, **When** a team member uploads, shows and deletes a
   presentation on it, **Then** the presentations the old service uses are not listed,
   changed or deleted.

---

### Edge Cases

- **Migration history mismatch**: if the hub's change history differs from what production has
  recorded (renamed or missing entries), the first migrate run could try to re-create existing
  tables. The change script must be reviewed and show no changes before it is run, both now
  against the copy and later at cutover against production.
- **Wrong database**: a mistyped setting could point the new service, or its migrate trigger,
  at the production database. Its settings must name the copy only, and the migrate trigger
  must be unable to reach production.
- **Shared files**: presentations are kept in file storage, not in the database, so the
  database copy does not include them. If the new service pointed at production's file
  storage, deleting or replacing a presentation there would delete or overwrite a production
  file. The new service must have its own file storage and starts with no presentations.
- **Tokens accepted by the wrong service**: the copy holds the same user accounts. If both
  services trusted the same sign-in tokens, a session from one would work on the other. Each
  service must accept only its own tokens. The copy also holds the old service's saved sign-in
  sessions and password reset codes, which would still work on the new service, so they are
  removed from the copy before the new service uses it.
- **Fixes during the parallel period**: until cutover, the old repository takes urgent fixes
  only, and each one is copied to the hub, so the two copies do not drift.
- **Copy goes stale**: the copy stops receiving production's new questions and accounts. That
  is expected; it can be refreshed from production whenever fresh data is needed for testing.
- **Cold starts**: on the free hosting tier, the new service sleeps when idle, so the first
  request after a pause is slow. This is acceptable while only the team uses it.
- **Secrets in copied files**: settings or launch files copied from the old repository may hold
  real connection strings or keys. The hub repository is public, so every copied file is
  checked before it is committed.

## Requirements *(mandatory)*

### Functional Requirements

**Behavior preserved**

- **FR-001**: Conference in the hub MUST keep every capability the old service has today,
  including: anonymous guest question submission with its abuse protection; host and co-host
  question pool, queue, reject, done, send-back and reorder; the venue display with its guest
  QR code and event title; live updates on host and display screens; co-host and speaker
  access; speaker presentations with page-by-page upload and display; admin controls; and
  sign-in, sign-out, session refresh, change password, forgot and reset password, and
  admin-only account creation.
- **FR-002**: Every role (guest, co-host, host, speaker, admin) MUST keep exactly the
  permissions it has today.
- **FR-003**: Conference in the hub MUST use the hub's per-app addresses for all of its
  endpoints, including live updates (for example `/api/conference/questions`). Request and
  response contents stay the same as today, except that a message naming an address names the
  new one.
- **FR-004**: The move MUST NOT change the database structure; the hub's change history
  produces exactly the schema production has today.

**In the hub**

- **FR-005**: Conference's back end, all its automated tests and its full database change
  history MUST live under `apps/conference/` and follow the hub's layout, naming and boundary
  rules.
- **FR-006**: Conference MUST NOT reference any other app, and MUST be listed in the hub's
  solution under the Conference folder.
- **FR-007**: Conference MUST build and pass its full test suite from a fresh clone, with
  database tests running against a throwaway local database, never against a hosted one.
- **FR-008**: Every file brought into the hub MUST be free of real secrets; secrets stay in
  local developer secrets and host environment settings.
- **FR-009**: The database change history MUST keep the same entries, in the same order, that
  production has already recorded, so the hub's change script applies nothing to production
  or to a copy of it.

**Automated checks**

- **FR-010**: A pull request touching `apps/conference/` or `shared/` MUST build Conference,
  run its tests and produce its database change script for review.
- **FR-011**: A pull request touching neither MUST NOT run Conference's checks.
- **FR-012**: Automated checks MUST never connect to a hosted database.

**New service**

- **FR-013**: Conference's back end MUST be deployable from the hub as its own hosted service,
  separate from the old one, and its database changes MUST be applied only by Conference's
  own migrate trigger (`conference-migrate-*`), never at startup.
- **FR-014**: The new service and its migrate trigger MUST use only the copy of the production
  database, never the production database itself.
- **FR-015**: Actions on the new service MUST NOT change or delete any file the old service
  uses.
- **FR-016**: The new service MUST NOT accept sign-in tokens issued by the old service, and the
  old service MUST NOT accept tokens issued by the new one.
- **FR-017**: The new service MUST accept browser requests only from the hub's web addresses
  (local development and, where needed, preview addresses), not from the old web front end.
- **FR-021**: Each time the copy is created or refreshed from production, guests' names and
  churches MUST be blanked, and all copied sign-in sessions and password reset codes removed,
  on the copy only and before the new service uses it.

**Old setup unchanged**

- **FR-018**: The old service, its web front end, its database, its files and its repository
  automation MUST keep working exactly as before; this feature changes nothing in the old
  repository or its hosted services.
- **FR-019**: Until cutover, the old repository MUST take urgent fixes only, and each fix MUST
  be copied to the hub's Conference within one week.

**Documentation**

- **FR-020**: The hub MUST record where Conference's earlier feature history lives (specs
  001–019 in the old repository), so later Conference specs can reference it.

### Key Entities

No new data. The database copy carries over Conference's existing records: questions, the
question queue and its state, the display state, and user accounts with their roles. Guests'
names and churches are blanked on the copy, and sign-in sessions and password reset codes are
removed from it (FR-021). Production keeps all of them.
Presentations and their pages live in file storage, not in the database, so they are not
part of the copy; the new service starts with none.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: 100% of the old repository's Conference tests exist and pass in the hub; none
  are skipped or deleted.
- **SC-002**: A new team member can go from a fresh clone of the hub to a passing Conference
  test run in under 30 minutes, following the hub's README files alone.
- **SC-003**: The first hub migrate run against the copy of production data applies 0
  database changes.
- **SC-004**: Every pull request touching Conference shows its check results within 15 minutes
  of being opened; pull requests touching only other areas run 0 Conference checks.
- **SC-005**: Every main flow, for every role, succeeds on the new service on the first full
  walkthrough by the team.
- **SC-006**: During this feature, 0 changes are made to the old service, its web front end,
  the production database or the production files, and 0 users report any difference.
- **SC-007**: 0 secrets are found in the hub repository after the move.

## Assumptions

- The source is the latest `conf-askusdotnet2026` branch of the old ARBCApps repository,
  including features 001–019.
- The current Conference web front end (Angular) is not moved. It stays in the old repository,
  keeps serving users through the old service, and is replaced by the React Conference
  screens at cutover.
- Sign-in and user accounts stay inside Conference for now; extracting them into the identity
  service is migration step 4, with its own data migration plan.
- Repeated code stays inside Conference for now; moving it into `shared/` is migration step 3.
- The hub's Neon project can hold a branch (copy) of the production Conference data, and the
  new service fits on the hosting free tier.
- The old service sends no emails, so a copy of real user accounts cannot message real users.
- The new service gets its own file storage, which it alone can reach; production's
  presentations are not copied into it (the team uploads test presentations instead).
- Project and namespace names may change to match the hub's conventions, as long as the
  recorded database change history stays compatible (FR-009).
- Conference's earlier specs (001–019) stay in the old repository, which remains readable,
  rather than being copied into the hub; this spec's folder starts the hub's Conference
  numbering at 001.
- A CI skeleton for the hub either exists before this feature or is created alongside it.
