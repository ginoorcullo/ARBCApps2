# Feature Specification: One sign-in for the whole hub

**Feature Branch**: `identity/identity-api`

**Created**: 2026-12-31

**Status**: Done on 2027-01-02, on the testing services. The real accounts move at cutover (step 5)

**Input**: User description: "Move sign-in out of Conference into a central identity service for the hub (migration step
4). One account per person with a role per app. Copy existing Conference accounts once, keeping their IDs and passwords."

## Context

Sign-in lives inside Conference today: its accounts, passwords, sessions and access levels. The hub is meant to have one
login for several apps, and an app may not read another app's data. So sign-in has to move out before a second app can
join.

This feature is step 4 of the hub migration plan (`documentation/architecture.md`). It creates the **identity service**,
the only part of the hub that knows passwords and starts sessions. Conference stops signing people in and only checks the
proof of sign-in that identity gives out.

**Who does what afterwards**

| Task | Today | After this feature |
| --- | --- | --- |
| Keep accounts and passwords | Conference | Identity |
| Sign in, stay signed in, sign out | Conference | Identity |
| Say which role a person has in an app | Conference, for itself only | Identity, for every app |
| Create accounts and give roles | Conference's Admins | Hub admins, for every app |
| Decide what a role may do | Conference | Each app, for itself. Conference's rules don't change |
| Take questions from guests without an account | Conference | Conference, unchanged |

**Out of scope**

- **Screens.** Sign-in, launcher and account pages come with the web app (step 5). This feature is the service behind them.
- **Moving real users.** Production accounts move at cutover (step 5). Here the move is built and rehearsed on the testing
  copy. The old service and production data are not touched.
- Roles for apps that aren't in the hub yet. The design allows them, but only Conference's roles are set up.
- Creating your own account, signing in with Google or similar, and a second sign-in step such as a phone code.
- Sending reset codes by email. It needs an email provider, and can be added later without changing how codes work.
- Editing a person's name, email or username after the account is created, and deleting accounts. Neither is possible
  today.

## Clarifications

### Session 2026-12-31

- Q: Are users the same people across all apps, or separate groups? → A: The same people. Each person has one account, with
  a role per app. No role in an app means no access to it. Guests still need no account.
- Q: How do existing Conference users move to identity? → A: Their accounts are copied once, keeping their IDs and
  passwords. Sessions are not copied, so everyone signs in again once. The copy is rehearsed on the testing database in
  this step, and real users move at cutover in step 5.
- Q: Who may create accounts and give roles? → A: Hub admins only. Being Admin in an app gives no power over accounts, and
  the owner chooses who becomes a hub admin.
- Q: How does a reset code reach someone who forgot their password? → A: A hub admin creates a one-time code and hands it
  over. Email can come later. On a developer's own computer, a requested code also still appears in the console log, as it
  does today.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Sign in once for the hub (Priority: P1)

A person with an account signs in with their email or username and password. They stay signed in for up to a week without
typing the password again, can see who they are signed in as and which role they have in each app, and can sign out.

**Why this priority**: every other story, and every later app, depends on it.

**Independent Test**: with one test account, sign in, see the account's name and roles, renew the session, sign out, and
confirm that the session can no longer be renewed.

**Acceptance Scenarios**:

1. **Given** an account, **When** the person signs in with the right password, using either their email or their username in
   any letter case, **Then** a session starts, and it states who they are and their role in each app.
2. **Given** a wrong password, an unknown login, a locked account or a turned-off account, **When** someone tries to sign
   in, **Then** all four get the same answer, so it never reveals whether an account exists.
3. **Given** five wrong passwords in a row, **When** the right password is tried within the next 15 minutes, **Then**
   sign-in is still refused; after 15 minutes it works.
4. **Given** a signed-in person, **When** their short-lived proof of sign-in runs out, **Then** the session can be renewed
   without a password until 7 days after they signed in, and renewing never extends those 7 days.
5. **Given** a renewal that was already used once, **When** it is used again, **Then** the whole session ends, because a
   second use means someone copied it.
6. **Given** a signed-in person, **When** they sign out, **Then** that session can't be renewed, and their sessions on
   other devices continue.

---

### User Story 2 - Conference accepts the hub's sign-in (Priority: P1)

A host, co-host, speaker or admin uses Conference with the session they got from identity. They can do exactly what their
role allowed before. Conference no longer handles passwords or starts sessions.

**Why this priority**: it proves that one sign-in works across separate services, which is the point of the hub.

**Independent Test**: sign in through identity as each Conference role and run the role walkthrough on Conference. Then
present an expired, altered or foreign proof of sign-in and see it refused.

**Acceptance Scenarios**:

1. **Given** a person with a Conference role, **When** they use Conference with their hub session, **Then** every action
   their role allowed before still works, and every action it didn't allow is still refused.
2. **Given** a signed-in person with no Conference role, **When** they open a part of Conference that needs a role, **Then**
   it is refused as not allowed, and not as "not signed in".
3. **Given** a person who is Admin in another app and Host in Conference, **When** they use Conference, **Then** they have
   a Host's permissions only.
4. **Given** a guest without an account, **When** they send a question or view the display, **Then** it works as before.
5. **Given** a proof of sign-in that is expired, altered, or made by anything other than this hub's identity service,
   **When** it is presented to Conference, **Then** it is refused.
6. **Given** identity can't be reached, **When** someone who is already signed in uses Conference, **Then** Conference keeps
   working until their current proof of sign-in runs out.
7. **Given** an Admin uploading a presentation on behalf of a speaker, **When** they choose the speaker, **Then** they see
   the names of the people who are Speakers in Conference, as before.
8. **Given** a record created before the move, **When** its "created by" detail is looked up, **Then** it still points to
   the same person.

---

### User Story 3 - Hub admins manage accounts and roles (Priority: P2)

A hub admin creates an account for someone, gives them a role in one or more apps, changes or removes a role later, and can
turn an account off when the person should no longer have access to anything.

**Why this priority**: creating accounts works today and must keep working. Changing a role or shutting someone out needs a
direct database edit today, and matters more once one account opens several apps.

**Independent Test**: as a hub admin, create an account with a Conference role, sign in as that person, change the role,
turn the account off, and check the effect of each change. Try the same as a Conference Admin and see it refused.

**Acceptance Scenarios**:

1. **Given** a hub admin, **When** they create an account with a name, email, username, first password and roles, **Then** that
   person can sign in and has exactly those roles.
2. **Given** an email or username that is already used, in any letter case, **When** a hub admin creates an account with it,
   **Then** it is refused, and the answer says which of the two is taken.
3. **Given** a person with a role in an app, **When** a hub admin changes or removes it, **Then** the change applies the next
   time their session renews, at most 15 minutes later, without signing in again.
4. **Given** a hub admin turns an account off, **When** the person tries to sign in or renew a session, **Then** it is refused,
   and access everywhere ends within 15 minutes. Turning the account on again restores the same roles.
5. **Given** the last remaining hub admin, **When** anyone tries to turn off that account or stop it from being a hub
   admin, **Then** it is refused.
6. **Given** a person who isn't a hub admin, including someone who is Admin in Conference, **When** they try any of the
   above, **Then** it is refused.
7. **Given** an identity service without a hub admin, **When** the owner runs the one-time setup for a new person or for an
   account that was moved, **Then** that person is the first hub admin, and running it again changes nothing.
8. **Given** a hub admin with no role in Conference, **When** they open a part of Conference that needs a role, **Then** it
   is refused, like for anyone else without a role.

---

### User Story 4 - Existing accounts carry over (Priority: P2)

Someone who already has a Conference account signs in to the hub with the same email or username and the same password.
They have the same role in Conference as before. All they notice is that they have to sign in again once.

**Why this priority**: real users must not lose access or be asked to reset their password at cutover. Rehearsing now shows
problems while they affect nobody.

**Independent Test**: run the copy on the testing database, compare the accounts before and after, and sign in with an
account whose password was set in Conference before the copy.

**Acceptance Scenarios**:

1. **Given** the accounts in the testing copy, **When** the move runs, **Then** every account exists in identity with the
   same ID, name, email, username and password, and with its old access level as its role in Conference. None of them is a
   hub admin until the owner or a hub admin makes them one.
2. **Given** a moved account, **When** the person signs in with the password they already had, **Then** it works.
3. **Given** a session or reset code from before the move, **When** it is used with identity, **Then** it is refused.
4. **Given** the move already ran, **When** it runs again, **Then** it adds only accounts that are missing, changes no
   existing account, and reports how many it added and skipped.
5. **Given** an account that can't be moved, for example because its email is already used in identity by a different
   person, **When** the move runs, **Then** nothing is changed, and the owner is told which account is the problem and why.

---

### User Story 5 - Change or recover a password (Priority: P3)

A signed-in person changes their password. Someone who forgot theirs asks a hub admin, who creates a one-time code and hands
it over. The person sets a new password with it, so the hub admin never knows the new password.

**Why this priority**: both exist today and must not be lost, but people can use the hub without them for a while.

**Independent Test**: change a password and check that other sessions end; then get a reset code, set a new password with
it, and check that the code doesn't work twice.

**Acceptance Scenarios**:

1. **Given** a signed-in person, **When** they change their password with the right current one, **Then** the new one works,
   this session continues, and all their other sessions end.
2. **Given** a signed-in person, **When** they give a wrong current password, **Then** it counts toward the lockout, like a
   failed sign-in.
3. **Given** a valid reset code, **When** a new password is set with it, **Then** every session of that account ends, any
   lockout is lifted, and the code can't be used again.
4. **Given** a code that is unknown, used, replaced by a newer one, or older than 30 minutes, **When** it is used, **Then**
   all of these get the same refusal.
5. **Given** an email that belongs to no account, **When** a reset is requested for it, **Then** the answer is the same as
   for a real account.
6. **Given** a person who forgot their password, **When** a hub admin creates a reset code for them, **Then** the hub admin
   sees the code once, and it can't be looked up again later.
7. **Given** identity runs on a developer's own computer, **When** a reset is requested for a real account, **Then** the code
   appears in the console log.
8. **Given** a hosted service, **When** a reset is requested, **Then** no code appears in the logs, and a code that a hub
   admin already handed over keeps working.

---

### User Story 6 - Identity is checked and released like the other services (Priority: P3)

A developer changes identity through a pull request with automatic checks. The owner releases it with its own release tag,
separately from Conference.

**Why this priority**: it is needed before anything is hosted, but the stories above can be built and tested without it.

**Independent Test**: open a pull request that changes only identity and see only its checks run. Then release identity and
Conference to their testing services and run the role walkthrough.

**Acceptance Scenarios**:

1. **Given** a pull request that changes identity, **When** it is opened, **Then** identity's checks run, and a failure
   blocks merging. Conference's checks don't run.
2. **Given** a pull request that changes shared code, **When** it is opened, **Then** the checks of both identity and
   Conference run.
3. **Given** a release tag for identity, **When** it is pushed, **Then** identity's database changes are applied first and
   identity is released after them, without releasing Conference.
4. **Given** both services are released for testing, **When** the role walkthrough runs, **Then** every step passes.

---

### Edge Cases

- **Two renewals at the same moment**: two browser tabs may renew the same session at once. Only one may succeed, and
  neither may end up with two valid renewals.
- **Accounts that never sign in**: Conference has a "Guest" access level that no signed-in person uses. An account with that
  level is moved with no role in Conference.
- **A role an app doesn't know**: if a proof of sign-in names a role Conference doesn't recognize, Conference treats it as
  no role, never as some default role.
- **Accounts left over from rehearsals**: passwords and roles may change in production after a rehearsal, and a second move
  doesn't overwrite existing accounts. So the real move at cutover must start from an identity store without rehearsed
  accounts.
- **Someone else asks for a reset**: anyone can request a reset for any email. While codes can't be delivered, such a request
  must do nothing, or a stranger could cancel the code a hub admin just handed over.
- **Rolling back**: if Conference has to return to its previous version, its own account data must still be there.
- **Old service, same data**: until cutover the old service signs people in from its own account data in production. Nothing
  in this feature may change or remove that data.
- **Testing and production mixed up**: a proof of sign-in made by the testing identity service must never be accepted in
  production, or the other way around.
- **Signing secret leaked or replaced**: the owner must be able to replace it. During a planned replacement nobody should be
  signed out. After a leak, everything signed with the old one must stop working at once.
- **Slow first sign-in**: on the free hosting tier, a service that was idle takes a while to wake up. The first sign-in may
  be slow, but it must not fail because of that.
- **Live updates**: an open live connection in Conference must not outlive the proof of sign-in it was opened with, or someone
  who was shut out would keep receiving updates. It closes at that moment, and connects again with the renewed one.
- **Records of old sessions**: used renewals must be kept until their session's 7 days are over, because they are how a
  copied one is noticed. After that they serve no purpose.

## Requirements *(mandatory)*

### Functional Requirements

**Accounts and roles**

- **FR-001**: Each person MUST have at most one account in the hub. Email and username MUST each be unique, ignoring letter
  case.
- **FR-002**: An account MUST be able to hold at most one role in each app, and different roles in different apps.
- **FR-003**: Having no role in an app MUST mean no access to anything in that app that needs a role.
- **FR-004**: Conference's roles MUST be Admin, Host, Co-Host and Speaker, with exactly the permissions they have today.
- **FR-005**: Only roles that the hub knows for an app may be given. Adding an app and its roles later MUST NOT need a
  change to existing accounts.
- **FR-006**: Guests MUST keep using Conference's guest features without an account.

**Signing in**

- **FR-007**: People MUST be able to sign in with either their email or username, plus their password.
- **FR-008**: Every refused sign-in MUST give the same answer in about the same time, whatever the reason.
- **FR-009**: Five failed attempts in a row MUST lock an account for 15 minutes.
- **FR-010**: A session MUST end 7 days after sign-in at the latest. Within it, proof of sign-in MUST be valid for 15
  minutes at a time and then need renewing.
- **FR-011**: Each renewal MUST work only once. Using one again MUST end the whole session.
- **FR-012**: People MUST be able to sign out of the current session, even when their proof of sign-in has already run out.
- **FR-013**: A signed-in person MUST be able to see their own name, email, username and role in each app.

**Passwords**

- **FR-014**: A password MUST be 8 to 128 characters and be stored only in a form that can't be turned back into the
  password.
- **FR-015**: A signed-in person MUST be able to change their password by giving the current one. This MUST end their other
  sessions. The new password MUST differ from the current one.
- **FR-016**: A person who forgot their password MUST be able to set a new one with a one-time code that is valid for 30
  minutes. This MUST end all their sessions.
- **FR-017**: A hub admin MUST be able to create a reset code for any account that is turned on. The code MUST be shown to
  them once and MUST NOT be readable afterwards. Any new code MUST cancel the older ones of that account.
- **FR-018**: A person MUST be able to request a reset code themselves, with the same answer whether or not the account
  exists. Where identity runs for local development, the code MUST be written to the console log. On a hosted service it
  MUST NOT appear in any log, and while there is no way to deliver it, the request MUST NOT create or cancel a code. No more
  than 3 codes per account per hour may be requested this way; codes created by a hub admin don't count toward that.

**Managing accounts**

- **FR-019**: Nobody except hub admins may manage accounts and roles. Being a hub admin is separate from any role in an
  app: an app's Admin has no power over accounts, and a hub admin has no access to an app without a role in it.
- **FR-020**: Hub admins MUST be able to see a list of accounts with their roles and whether they are turned on, create an
  account, give, change or remove a role, turn an account off or on, and make someone a hub admin or stop them being one.
- **FR-021**: A role change, or turning an account off, MUST take effect everywhere within 15 minutes.
- **FR-022**: Once a hub admin exists, there MUST always be at least one whose account is turned on.
- **FR-023**: The owner MUST be able to make the first hub admin, either as a new account or from a moved one, with a one-time
  setup that is not reachable over the internet.

**Trust between identity and the apps**

- **FR-024**: Only identity may create proof of sign-in. Apps MUST be able to check it but MUST NOT hold anything that lets
  them create it.
- **FR-025**: Each app MUST use only its own role from the proof of sign-in, and MUST decide by itself what that role may do.
- **FR-026**: An app that is running MUST be able to check proof of sign-in without contacting identity for each request.
- **FR-027**: The way apps check proof of sign-in MUST live in `shared/`, once, for every app to use.
- **FR-028**: The testing services, the production services and the old service MUST each refuse proof of sign-in made for
  the others.
- **FR-029**: The owner MUST be able to replace the signing secret without signing everyone out, and to stop trusting an old
  one at once.

**Conference**

- **FR-030**: Conference MUST accept only proof of sign-in from identity, and MUST NOT sign people in, renew sessions, or
  create or change accounts any more.
- **FR-031**: Conference MUST keep working for every role and for guests exactly as before, apart from where people sign in
  and manage accounts.
- **FR-032**: Conference MUST still be able to show the names of the people who are Speakers in Conference. It MUST get them
  from identity, limited to ID and name, and only for people with a role in Conference.
- **FR-033**: Conference's own account data MUST stay in place, unused, until after cutover. Removing it is a later feature.

**Moving accounts**

- **FR-034**: The move MUST copy every Conference account with its ID, name, email, username and password as they are, and
  turn its access level into its Conference role. It MUST NOT make anyone a hub admin.
- **FR-035**: The move MUST NOT copy sessions, reset codes, failed attempts or lockouts.
- **FR-036**: The move MUST be all or nothing, safe to run again, and MUST report how many accounts it added and skipped.
  Its output MUST NOT show passwords in any form.
- **FR-037**: The move MUST be started by the owner. Neither identity nor Conference may run it, and neither may be able to
  read the other's data.
- **FR-038**: In this feature the move MUST run on the testing copy only.
- **FR-039**: The steps to repeat the move at cutover MUST be written down, including how to check the result and how to go
  back.

**Upkeep, checks and release**

- **FR-040**: Records of sessions that ended by passing their 7 days MUST be removed regularly without anyone having to do
  it. Records of sessions whose 7 days aren't over MUST be kept, including used renewals.
- **FR-041**: Identity MUST record sign-ins, failed sign-ins, lockouts, copied renewals, password changes and resets,
  reset codes created by a hub admin, and changes to accounts and roles, with who did it. These records MUST NOT contain
  passwords, codes or proof of sign-in. The only exception is the code in a developer's console log (FR-018).
- **FR-042**: Every account and role MUST show who created and last changed it, and when.
- **FR-043**: Identity MUST have its own data that no app reads, its own automatic checks, and its own release tag. Its
  database changes MUST NOT run when it starts.
- **FR-044**: Identity MUST refuse to start when a required setting is missing or unsafe, naming the setting but never
  showing a secret value.
- **FR-045**: Browsers MUST only be able to use identity from an explicit list of the hub's web addresses.
- **FR-046**: `identity/README.md`, Conference's README, the walkthrough script, the migration plan and the to-do list MUST
  describe the new situation when the feature is finished.

### Key Entities

- **Account**: one person in the hub. Has an ID that never changes, a name, an email, a username, a protected password,
  whether it is turned on, whether it is a hub admin, and its failed attempts and lockout.
- **App**: an app in the hub that people can have a role in. Conference is the first.
- **Role in an app**: links one account to one app with one role. An account has none, one or several, at most one per app.
- **Session**: one sign-in on one device, ending after 7 days at the latest. It is a chain of renewals, each usable once.
- **Reset code**: a one-time code to set a new password, tied to one account and valid for 30 minutes. Created by a hub admin,
  or requested by the person.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: One sign-in gives access to every app the person has a role in, with 0 extra sign-ins.
- **SC-002**: 100% of the accounts in the testing copy move with the same ID and role, and every sampled account whose
  password is known to the team signs in with that password.
- **SC-003**: Every step of the role walkthrough passes on the testing services, with 0 differences in what each Conference
  role may do.
- **SC-004**: Expired, altered and foreign proof of sign-in is refused in 100% of the tested cases.
- **SC-005**: Someone whose role was removed or whose account was turned off has lost access everywhere within 15 minutes.
- **SC-006**: While identity is stopped, people who are already signed in keep using Conference until their proof of sign-in
  runs out.
- **SC-007**: With identity awake, signing in takes under 2 seconds. After it was idle, it takes under 90 seconds and doesn't
  fail.
- **SC-008**: 24 hours after a sign-in on a service that is in use, 0 session records older than their 7 days plus one day
  remain.
- **SC-009**: Changing a role, shutting someone out or helping someone who forgot their password takes a hub admin under 1
  minute and 0 direct database edits.
- **SC-010**: During this feature, 0 changes are made to the old service, the old repository or production data, and 0
  secrets are committed.

## Assumptions

- **Times and limits stay as they are in Conference**: 15 minutes, 7 days, 5 attempts, 15-minute lockout, 30-minute codes, 3
  codes per hour. They remain settings that the owner can change.
- **One proof of sign-in covers all apps.** It lists the person's role in each app, and each app looks only at its own. This
  follows the existing architecture decision.
- **No web screens use the hub's Conference yet**, only the team's walkthrough script. So its sign-in addresses can move to
  identity without a transition period.
- **The hub admin hands a reset code over in a safe way**, for example in person or by phone, after making sure who is asking.
- **Turning an account off is new.** Conference can't do it today. It is included because one account now opens several
  apps, so shutting someone out must be a single step.
- **Conference must ask identity for speaker names**, so the speaker list and an Admin's upload for a speaker fail with a clear
  message while identity can't be reached. Everything else in Conference keeps working, including a speaker's own upload.
- **Copying account data once is a task done by the owner**, not one app reading another app's data. That is how it fits the
  constitution's rule on app independence.
- The identity service uses the shared code from step 3 and Conference's existing sign-in code as its starting point.
- Identity runs as its own hosted service, whatever the team later decides about sharing one service between small apps.
- The feature is large. Its stories can be built, reviewed and merged in several pull requests, and Conference switches over
  only when identity is running.
