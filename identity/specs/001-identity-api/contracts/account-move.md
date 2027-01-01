# Contract: Moving Conference's accounts

**Feature**: [../spec.md](../spec.md) (FR-034 to FR-039) | Research R6, R7

`identity/tools/Move-ConferenceAccounts.ps1`, run by the owner. In this feature it runs on the testing copy only.

## What is copied

| From Conference | To identity |
| --- | --- |
| `User.Id`, names, `Email`, `Username`, audit columns | The same, unchanged |
| `UserDetails.Password`, audit columns | The same, unchanged |
| `AccessId` 1 Admin, 2 Host, 4 CoHost, 5 Speaker | Role `Admin`, `Host`, `CoHost` or `Speaker` in `conference`, with the account's audit values |
| `AccessId` 3 Guest | No role |
| Failed attempts, lockout, sessions, reset codes | Not copied. Every account starts on and unlocked |

Nobody becomes a hub admin.

## Rules

- **One transaction.** Any problem cancels everything.
- **An ID that is already in identity is skipped**, whatever has changed on either side.
- **Stops without changing anything when** an account to add has an email or username that identity already uses for a
  different ID, an access level that isn't in the list above, or no password. It names the account IDs and the reason.
- **Stops too when** fewer or more accounts arrive than were counted just before, so a broken connection can't move half of them.
- **Prints only** the counts `read`, `added` and `skipped`, or the reason it stopped. Never passwords or hashes.

## Checks before it starts

The script takes both connection strings from the clipboard, never prints them, and stops unless:

- both are direct strings, and both sign in;
- the first database has Conference's user tables, and the second has identity's tables;
- in this feature: both are on the `conference-hub` branch, checked by the compute ID like `Initialize-NeonBranch.ps1` does;
- the owner types `MOVE` after seeing the number of accounts on both sides.

## Checking the result

1. `read` equals `added` + `skipped`, and equals the number of accounts in Conference.
2. The script compares both sides again and reports the number of accounts whose ID, name, email, username, role or password
   differs. After a first move, it must be 0. After a later one, it also lists skipped accounts that someone changed in the
   meantime, which is fine. An account that was just added and differs is an error.
3. Someone whose password the team knows signs in to identity with it.

## At cutover (step 5)

This is the order to follow then. Step 5's own plan adds the details.

1. Create an **empty** identity database for production. Never reuse one with rehearsed accounts: the move skips accounts that
   are already there, so old passwords and roles would stay.
2. Stop account changes on the old service. In practice: stop the service.
3. Run the move from production to the new identity database, and check the result as above.
4. Set up the first hub admin, then start identity and the hub's Conference with production settings.
5. Sign in as each role.

**Going back**: start the old service again. Its accounts were only read, so they are exactly as they were. Passwords that
people changed in identity in the meantime are lost, so decide quickly.
