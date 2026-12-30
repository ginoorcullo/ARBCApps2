# Feature Specification: Common libraries for every hub API

**Feature Branch**: `shared/common-libraries`

**Created**: 2026-12-29

**Status**: Draft

**Input**: User description: "Migration step 3: move the code every hub API needs out of Conference into shared
libraries in `shared/`, with no change in behavior, so the identity API (step 4) and later apps reuse it instead of
copying it."

## Context

Conference is the only back end in the hub today, so the code every back end needs still lives inside it: how expected
failures are described, how input is checked, how records get their "created by" and "updated by" details, and how the
service checks its settings when it starts. The identity service comes next and needs the same things. An app may not use
another app's code, so without this step the team would have to copy it.

This feature is step 3 of the hub migration plan (`documentation/architecture.md`). It moves that common code into
`shared/` and makes Conference use it from there. It is a **move, not a rewrite**: nobody who uses Conference should be
able to tell that anything changed.

**What moves**

| Common piece | What it does |
| --- | --- |
| Outcome of an operation | Says whether an operation succeeded, and if not, why (invalid input, not found, conflict and so on) |
| Input checking step | Checks every request before its use case runs, and reports all invalid fields at once |
| Audit details | Records who created and last changed each record, and when |
| Database setting check | Stops the service at startup when its database setting is missing, unreadable or doesn't require encryption |
| Error responses | Turns every kind of expected failure into the same error format for clients |
| Hosting basics | Listens on the port the host provides, and sees the client's real address behind the host's proxy |
| Allowed web addresses | Reads and checks the list of web addresses that may call the service from a browser |

**Out of scope**

- **Checking sign-in tokens.** It moves in step 4, when identity starts signing tokens a different way. Moving today's
  version would mean doing the work twice.
- Anything only Conference needs: its access levels, how it reads the signed-in user, the limit on guest questions, live
  updates and presentations.
- New behavior, endpoints, settings or database changes.
- Shared code for the web app (`packages/`), which starts with step 5.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Conference runs on the shared code with no visible difference (Priority: P1)

A developer opens Conference and finds the common code in `shared/`, once, with no second copy left inside Conference.
Conference behaves exactly as before for guests, hosts, speakers and admins.

**Why this priority**: this is the feature. The other stories only have value once the code has moved safely.

**Independent Test**: on a fresh clone, build Conference and run its full test suite; compare the full database change
script from before and after the move.

**Acceptance Scenarios**:

1. **Given** the common code has moved, **When** Conference's full test suite runs, **Then** every test that passed
   before passes, with no change to what any test checks.
2. **Given** a request with several invalid fields, **When** it is sent to Conference, **Then** the response has the same
   status, error code, messages and field list as before.
3. **Given** a signed-in user changes a record, **When** it is saved, **Then** the record shows that user and the time as
   its last change, and its creation details stay the same.
4. **Given** a guest who isn't signed in sends a question, **When** it is saved, **Then** the record shows the reserved
   system identity, as before.
5. **Given** the move is complete, **When** the full database change script is generated, **Then** it is identical to the
   one from before the move.
6. **Given** the move is complete, **When** a reviewer searches Conference for the moved pieces, **Then** no copy of them
   is left.

---

### User Story 2 - Changes to shared code are checked and released safely (Priority: P2)

A developer changes something in `shared/` and opens a pull request. The hub automatically runs the shared code's own
tests and the checks of every API that uses it. Conference can still be packaged and released from the hub as before.

**Why this priority**: one mistake in shared code can break every API at once. The checks must be in place before a second
API depends on it.

**Independent Test**: open a pull request that changes only a file under `shared/` and see that the shared tests and
Conference's checks run. Then release Conference to its testing service and run the role walkthrough.

**Acceptance Scenarios**:

1. **Given** a pull request that changes only shared code, **When** it is opened, **Then** the shared code's own tests and
   all of Conference's checks run, and a failure in either blocks merging.
2. **Given** a pull request that touches neither `shared/` nor any API, **When** it is opened, **Then** none of these tests
   run.
3. **Given** the move is merged, **When** Conference is released to its testing service, **Then** no database change is
   applied, the service reports healthy, and every step of the role walkthrough passes.

---

### User Story 3 - The next API starts from the shared code (Priority: P3)

A developer starts the identity service. They get the outcome type, input checking, audit details, startup checks and
error format from `shared/`, without copying code and without using anything that belongs to Conference.

**Why this priority**: this is why the move happens now, but its full value only shows in step 4.

**Independent Test**: use every shared piece from code that has no link to Conference (the shared code's own tests do
this), and confirm that everything works.

**Acceptance Scenarios**:

1. **Given** an API with its own user roles, **When** it uses the shared audit step, **Then** it only has to say who the
   current user is, and never has to know Conference's access levels.
2. **Given** an API that only needs the outcome type in its business rules, **When** it uses the shared code for that,
   **Then** it gets no database, web or other third-party code along with it.
3. **Given** a developer new to the shared code, **When** they read its README, **Then** they can tell what each part
   offers, which layer of an API may use it, and what doesn't belong there.

---

### Edge Cases

- **Conference details hidden in common code**: today's audit step depends on a description of the current user that
  includes Conference's access levels, and one startup message shows Conference's web address as its example. Shared code
  must need only the user's identity, and use a neutral example.
- **The move looks like a database change**: records get their audit details from a common base that moves. If that were
  detected as a changed structure, an unneeded database change would be produced. The structure must be seen as unchanged.
- **Rules that differ per app**: which kinds of requests and extra headers a browser may send differ per app. Only the list
  of allowed web addresses and its check are shared; the rest stays in each app.
- **Bad settings at startup**: a missing, unreadable or unencrypted database setting must still stop the service, and the
  message must never show the setting's value, because it contains a password.
- **A shared change that suits one API and breaks another**: it can't be merged until the checks of every API pass.
- **Merged but not released**: Conference is only released by its own release tag, so a merged shared change reaches the
  hosted service with Conference's next release, not before.
- **Something goes wrong after the release**: the database doesn't change, so the previous version can be released again
  without undoing anything.
- **Urgent fixes in the old repository**: until cutover, fixes made there are copied to the hub. A fix to code that has
  moved now belongs in `shared/`, not in Conference.

## Requirements *(mandatory)*

### Functional Requirements

**Behavior preserved**

- **FR-001**: Conference MUST answer every request exactly as before: same addresses, statuses, contents, error codes and
  messages.
- **FR-002**: The move MUST NOT change the database structure or add a database change.
- **FR-003**: Every setting MUST keep its name, meaning and default. A setting that stops the service at startup today MUST
  still stop it.
- **FR-004**: Startup messages MUST keep naming the setting and the problem, and MUST NOT show a database setting's value.
  Their wording may change only where it names Conference (FR-008).

**Shared code**

- **FR-005**: Every piece listed under "What moves" MUST live in `shared/` and be defined only once. Conference MUST use it
  from there and keep no copy.
- **FR-006**: Shared code MUST NOT use or depend on any app.
- **FR-007**: The shared audit step MUST need only the current user's identity, and MUST record the reserved system identity
  when nobody is signed in.
- **FR-008**: Shared code MUST NOT contain app-specific business rules, access levels, addresses or names. This includes its
  comments.
- **FR-009**: The shared code MUST be split so that each layer of an API can use what it needs without getting
  dependencies its layer may not have. In particular, the part used by business rules MUST have no third-party
  dependencies.
- **FR-010**: The feature MUST NOT bring in any third-party package the hub doesn't already use.

**Tests and checks**

- **FR-011**: Every existing test of a moved piece MUST be kept, either next to the shared code or in Conference. A test may
  change only in the names and locations it refers to, not in what it checks.
- **FR-012**: The shared code's logic MUST have its own tests that run without Conference.
- **FR-013**: A pull request that changes `shared/` MUST run the shared code's tests and the checks of every API that uses
  it, and a failure MUST block merging. The required checks that protect `main` today MUST keep working.
- **FR-014**: Conference MUST still build from a fresh clone, on its own (without loading other apps), and as the package
  its host runs.

**Release and documentation**

- **FR-015**: Conference MUST be released from the hub to its testing service after the move, and pass the role
  walkthrough there. The old service and production data MUST NOT be touched.
- **FR-016**: `shared/README.md` MUST describe each part, which layer of an API may use it, and what doesn't belong in
  shared code.
- **FR-017**: The migration plan, the to-do list and the project status MUST show step 3 as done when the feature is
  finished.

### Key Entities

No new data, and no stored data changes. Two existing ideas become shared:

- **Audit details**: who created a record and when, and who last changed it and when. Every stored record has them.
- **System identity**: the reserved identity recorded when no signed-in user made the change, such as for guests and
  starting data. It keeps its current value, because existing records already use it.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: 100% of the tests that existed before the move still exist and pass, and none checks less than before.
- **SC-002**: The full database change script is identical before and after the move, and the release to the testing
  service applies 0 database changes.
- **SC-003**: Each common piece exists exactly once in the hub, with 0 copies left in Conference.
- **SC-004**: Every step of the role walkthrough passes on the testing service on the first release after the move.
- **SC-005**: A pull request that changes only shared code shows the results of the shared tests and of every API that uses
  it within 15 minutes.
- **SC-006**: Every shared piece can be used with 0 references to Conference.
- **SC-007**: 0 settings are added, renamed or removed, and 0 new third-party packages are added to the hub.
- **SC-008**: During this feature, 0 changes are made to the old service, the old repository or production data.

## Assumptions

- Conference is the only API in the hub, so it is the only one that switches over in this feature. Identity uses the shared
  code from its first day.
- All the pieces listed move now, although only Conference uses them today, because the identity service in step 4 needs
  each of them.
- Each API runs as its own service. If the team later decides to run several small apps in one service (an open question
  in `documentation/architecture.md`), settings that are per service today, such as the database setting, are revisited
  then.
- Giving a shared library a package that Conference already uses, at the same version, doesn't count as a new package.
- Moving the code out of Conference changes the names other code refers to, so many files change in small ways. That is
  expected and doesn't count as a change in behavior.
- Comments that point to features in the old repository are rewritten to stand on their own when their code moves,
  because shared code is read by people who don't work on Conference.
- The release uses the existing testing service, its copy of the data and the existing walkthrough script
  (`apps/conference/README.md`).
- Under the constitution, a refactor with no behavior change doesn't strictly need a spec. This one has a spec because it
  sets up the base every later API is built on.
