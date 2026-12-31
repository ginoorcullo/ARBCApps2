# Research: One sign-in for the whole hub

**Feature**: [spec.md](spec.md) | **Date**: 2027-01-01

Each entry gives the decision, the reason and what else was considered. "Tried" means it was run in a throwaway project or
container on 2027-01-01, not only read about.

## R1. Access tokens: RS256, with every app role in one token

**Decision**: identity signs a JWT with a 2048-bit RSA private key (RS256). The token has one claim per app the person has a
role in, named `role.<app>`: `"role.conference": "Host"`. Each app reads only its own claim, by setting that name as its role
claim type. The full list of claims is in [contracts/access-token.md](contracts/access-token.md).

**Rationale**: with its own claim as the role claim type, an app can't see another app's role by accident (FR-025), and
Conference's existing `RequireRole` policies work unchanged. No transformation code is needed.

**Tried**, with the token library the hub already uses: a Host in Conference who is Admin in another app is only a Host in
Conference. These are all refused: another key, another issuer, an expired token, a payload changed to `Admin`, `alg: none`,
and a token signed with HS256 using the public key as its secret. Signing takes under 1 ms and the token has about 860
characters.

**Alternatives considered**: one `roles` claim holding JSON (every app needs parsing code, and could read the wrong entry); one
token per app (more sign-in steps and more to refresh, for no gain today); ES256 (shorter, but the constitution says RS256).

## R2. Apps get the public key from a setting

**Decision**: every API has the list `HubToken:PublicKeys`. A public key is not a secret. The key's ID (`kid`) is calculated
from the key itself (its standard thumbprint), so there is no extra ID to configure and mix up.

**Rationale**: an API can check tokens from its first request, even while identity sleeps or is down (FR-026, SC-006).

**Replacing the key** (FR-029), tried with two trusted keys:

1. Add the new public key to every API, next to the old one.
2. Give identity the new private key.
3. After 20 minutes, remove the old public key everywhere.

Nobody is signed out. After a leak, do all three at once: old access tokens stop working immediately, and clients renew with
their refresh token, which doesn't depend on the signing key.

**Alternatives considered**: identity publishes its keys at an address and apps download them (JWKS). It is the common choice
with many apps and makes replacing a key easier. But on the free tier, an app that wakes up while identity sleeps would have
to wait about a minute for the keys, or refuse everyone. Look at it again when there are more than three or four apps.

## R3. Shared token checking in `Shared.Api`

**Decision**: `AddHubAuthentication(configuration, appCode)` in `Shared.Api` reads the `HubToken` settings, checks them at
startup and sets up token checking. `Shared.Api` gets the package `Microsoft.AspNetCore.Authentication.JwtBearer` 10.0.15,
which Conference uses today at that version. The claim names are constants in `Shared.Domain` (`HubClaims`), because
identity's Infrastructure writes them and every Api project reads them, and `Shared.Domain` is the only library both have.

Identity checks its own tokens the same way. At startup it also checks that its public key list contains the public half of
its private key, so a mismatch stops the release instead of refusing everyone.

**What stays in Conference**: accepting the token in the address for live updates, its policies, and how it reads its role.

## R4. "Hub admin" is a role in an app called `hub`

**Decision**: the hub itself is in the list of apps, with code `hub` and one role, `Admin`. A hub admin is someone with that
role.

**Rationale**: giving and taking away the hub admin role is then the same action as any other role, with the same checks,
audit details and token claim (`role.hub`). It is still separate from every app's role (FR-019), because each app reads only
its own claim.

**The last hub admin** (FR-022): two hub admins could remove each other at the same moment. Every change that takes away a hub
admin also raises a version number on the `hub` row. The second change then conflicts and is refused, like Conference's queue
version today.

**Alternatives considered**: an `IsHubAdmin` column (a second mechanism for the same thing).

## R5. Apps and roles are rows, added by a migration

**Decision**: tables `App` and `AppRole`, filled by migrations. `UserAppRole` has the account and the app as its key, so the
database itself allows only one role per app (FR-002). It refers to `AppRole` by app and role together, so a role that doesn't
exist for that app can't be stored (FR-005). Tried: `hub` with role `Host` is refused.

Keys are readable texts (`conference`, `Host`), so creating a token needs no extra lookups.

**Alternatives considered**: enums in code (every new app's roles would then need identity's code to change in more places);
roles managed through the API (nobody needs it yet).

## R6. A database of its own, and a limited login per service

**Decision**: identity gets its own database, `identity`, on the same Neon branch as the testing copy of Conference. Each
service signs in with its own limited role:

| Role | Used by | May do |
| --- | --- | --- |
| The branch's existing role | The migrate workflows and the owner's scripts | Everything |
| `identity_app` (new) | Identity on Render | Read and write identity's rows. Can't open Conference's database |
| `conference_app` (new) | Conference on Render | Read and write questions, and read their statuses. Can't open identity's database, nor read Conference's old user tables |

**Rationale**: FR-037 says neither service may be able to read the other's data. Roles made in Neon's console can read every
database in the project, and that can't be taken away
([Neon: Manage roles](https://neon.com/docs/manage/roles)). Conference uses such a role today. Roles made with SQL start with
nothing. A service that can't change tables also does less damage if its login leaks.

Tried on PostgreSQL 17 with a stand-in for Neon's console role: each limited role is refused by the other database, can't
create tables, and can use tables that a later migration adds.

**Creating the passwords**: Neon keeps passwords typed in SQL in its statement history, so the script sets a random temporary
one and the owner then resets it in the console.

**A side effect to remember**: "Reset from parent" on that branch also removes the `identity` database. The steps to recreate
it are the same ones as for the first setup ([quickstart.md](quickstart.md) step 6).

**Alternatives considered**: a schema in Conference's database (shares its login and history table); a separate Neon project
now (planned as its own to-do for the whole hub).

## R7. Moving accounts with a script the owner runs

**Decision**: `identity/tools/Move-ConferenceAccounts.ps1` reads the accounts with one `psql` and passes them straight to a
second one, inside a throwaway container. The second runs `move-conference-accounts.sql` in a single transaction. Passwords are
never written to disk or shown. Details: [contracts/account-move.md](contracts/account-move.md).

**Rationale**: neither service needs access to the other's data, and nothing about the move stays in either service's code.
The team already uses scripts of this kind for the Neon branch.

**Tried** with one account per access level: the first run added 5, the second added 0 and skipped 5, a username already used by
someone else cancelled the whole run, and the password text arrived unchanged.

The SQL file is also run by identity's integration tests, so the rules are tested in CI and not only by hand.

**Alternatives considered**: a command inside the identity API (it would have to read Conference's tables, against the
constitution); a migration (runs again for every new database, and mixes data with structure).

## R8. Conference stops using its user tables without dropping them

**Decision**: Conference's user, session and reset code classes are removed from its code. EF Core then generates a migration
that drops their tables. That migration is **emptied by hand** and named `StopUsingUserTables`, so only EF's record of the model
changes and the tables stay (FR-033). A test checks that the migration contains no operations.

**Rationale**: keeping unused classes only to stop EF from dropping tables would leave code nobody may delete without knowing
why. The old service still needs these tables in production until cutover.

**Tried** in a small project: EF generated a `DropTable`. After emptying the migration, EF reported no pending model changes,
and the script only added the history entry.

**Later**: the feature that removes the tables writes that migration by hand, because EF no longer knows them. This is noted in
the migration and in the to-do list.

**Alternatives considered**: `ExcludeFromMigrations()` (keeps all the classes); not removing anything until cutover (Conference
could still sign people in, against FR-030).

## R9. Speaker names

**Decision**: two sources, both from identity:

- **A speaker uploading for themselves**: the name comes from the token's `name` claim. No call to identity.
- **An Admin choosing a speaker**: Conference calls `GET /api/identity/apps/conference/people?role=Speaker` and passes on the
  Admin's own token.

Identity answers only people who have a role in that app, with IDs and names only (FR-032). If identity doesn't answer within
20 seconds, Conference returns 503 with a clear message.

**Rationale**: passing on the caller's token needs no extra secret between the services, and identity can see who is asking.
Using the token for a speaker's own upload means speakers don't depend on identity being awake during the event.

**A consequence**: anyone with a Conference role could call identity directly and see the names of other people with a role
there. That is a little more than Conference shows today. It is limited to names, and only within the same app.

**Alternatives considered**: a copy of names in Conference (has to be kept up to date); a service password for Conference (one
more secret).

## R10. Live connections end when the token does

**Decision**: Conference's two live-update hubs close a connection when its token expires
(`CloseOnAuthenticationExpiration`). The client connects again with its renewed token.

**Rationale**: today a connection stays open for as long as the browser does. Someone whose account was turned off would keep
receiving live messages, including the presenter's name and page, which FR-021 doesn't allow. No web page uses the hub's
Conference yet, so this is the cheapest moment to change it. The React screens (step 5) must reconnect and reload their data,
which they need for lost connections anyway.

**Tried** with a 5-second token: without the option the connection was still open after 12 seconds, and with it the connection
closed after 5.

**Tolerance**: tokens stay valid for up to 30 seconds past their 15 minutes, to allow for clock differences. This is how
Conference works today.

## R11. Removing old session records without a timer

**Decision**: each successful sign-in also deletes refresh tokens whose 7 days are over. An index on the expiry date keeps this
fast. If the clean-up fails, it is logged and the sign-in still succeeds.

**Rationale**: the free host sleeps, so a timer inside the service isn't reliable (`ai-context/hosting.md`), and an outside
schedule is one more thing to run. Used tokens that haven't expired are never deleted, because they are how a copied token is
noticed (FR-040).

**Alternatives considered**: a scheduled GitHub workflow (needs database access from a schedule); `pg_cron` (keeps the database
awake).

## R12. Reset codes

**Decision**: a hub admin creates a code with `POST /api/identity/accounts/{id}/reset-code`. The answer holds the code once, and
only its hash is stored. The person then uses the existing reset address with it.

For requests by the person, the sender says whether it can deliver. In Development it writes the code to the console log, as
today. Everywhere else it can't deliver, so the request stores nothing and cancels nothing (FR-018). Adding email later means
adding one sender.

Turning an account off cancels its unused codes and ends its sessions.

## R13. The first hub admin

**Decision**: a command, `first-hub-admin`, that is part of the identity program but never starts the web service, like
Conference's `seed-admin` today. If a hub admin exists, it does nothing. If the given username belongs to an account, that
account gets the role and keeps its password. Otherwise it creates the account.

The owner runs it from their own computer with the script `identity/tools/Add-FirstHubAdmin.ps1`, because the free host has no
cheap way to run a command.

## R14. Reuse of Conference's sign-in code

**Decision**: copy Conference's sign-in code and tests to identity and adapt them. Remove them from Conference in a later pull
request, when it switches over. In between, both exist, because Conference must keep working.

**What moves to `shared/` now, because identity is the second API that needs it**: the database retry settings and the health
check that reports the running commit. **What doesn't**: saving with error mapping (each API maps its own errors), and the
case-insensitive text setting (only identity uses it afterwards).

## R15. Workflows

**Decision**:

- `identity-ci.yml`, built like Conference's, with the checks `Identity – detect changes`, `Identity – build and test` and
  `Identity – API container`.
- The "detect changes" step moves to `.github/scripts/detect-changes.sh`, used by all three CI workflows. The names of the
  existing required checks don't change.
- The release steps move to one reusable workflow, `release-api.yml`. `conference-migrate.yml` and `identity-migrate.yml` become
  short callers with their own tag and GitHub environment.

**Rationale**: step 3 decided to extract the detection step when a third copy was due
(`shared/specs/001-common-libraries/research.md` R8). The release workflow is about 300 lines, and a fix in one copy would be
forgotten in the other. A job that names a GitHub environment gets that environment's secrets inside a reusable workflow too
([GitHub: Reuse workflows](https://docs.github.com/en/actions/how-tos/reuse-automations/reuse-workflows)).

**CI isn't made reusable**, because that would rename required checks and block open pull requests.

## R16. Hosting identity

**Decision**: a third free Render service with auto-deploy off, released only by `identity-migrate-*` tags.

**What to know about the free tier** ([Render: Deploy for free](https://render.com/docs/free)): a service sleeps after 15
minutes without traffic and takes about a minute to wake up, which fits SC-007. All free services in one workspace share 750
hours a month, and when those are used up, all of them stop until the next month. So nothing may ping identity to keep it
awake.

## R17. Packages

No package is new to the hub. Identity uses the ones Conference has, at the same versions, including the pinned
`Microsoft.Bcl.Cryptography`. `Shared.Api` gets the JWT package (R3), and Conference drops the packages only sign-in used.

## R18. Security events

**Decision**: identity keeps Conference's security event log, which writes account IDs to the service's log and never secrets. New
events: account turned off or on, role given, changed or removed, and reset code created by a hub admin, each with the ID of who
did it (FR-041).

Removing a role deletes its row, so this log is the only record of who removed it. The host keeps logs for a limited time only.
A permanent history would be a new table, and nobody needs it yet.

## Left out on purpose

- **A limit on sign-in attempts per network address.** The lockout protects each account, as today. Consider it before cutover,
  because identity is reachable by anyone.
- **Removing expired reset codes.** There are few, and the hourly limit counts recent ones.
