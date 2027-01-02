# Quickstart: check that the hub's sign-in works

**Feature**: [spec.md](spec.md) | **Contracts**: [contracts/](contracts/) | **Date**: 2027-01-01

Run the commands from the repository root. Steps 1 to 5 are local and need no hosted service. Steps 6 to 9 are for the owner,
after the code is merged. The scripts named here are part of this feature.

**You need**: .NET SDK 10.0.100 or later, Docker Desktop running, and an empty PostgreSQL database of your own for step 2, with
encrypted connections ([identity/README.md](../../README.md) shows how to start one in Docker).

## 1. Build and test

```powershell
dotnet test shared/shared.slnf
dotnet test identity/identity.slnf               # needs Docker
dotnet test apps/conference/conference.slnf      # needs Docker
```

**Expect**: everything passes. The sign-in tests that left Conference exist in identity (compare the test names from before the
switch).

## 2. Run both services locally

```powershell
powershell -ExecutionPolicy Bypass -File identity/tools/New-SigningKey.ps1 -Local   # sets the keys in user-secrets, shows nothing
dotnet user-secrets set "ConnectionStrings:Default" "<local connection string>" --project identity/Identity.Api
dotnet user-secrets set "ConnectionStrings:Migrations" "<local connection string>" --project identity/Identity.Api
dotnet ef database update --project identity/Identity.Infrastructure --startup-project identity/Identity.Api
```

Set `BootstrapAdmin:*` in user-secrets, then create the first hub admin and start both services in two terminals:

```powershell
dotnet run --project identity/Identity.Api -- first-hub-admin
dotnet run --project identity/Identity.Api --launch-profile http
dotnet run --project apps/conference/Conference.Api --launch-profile http
```

**Expect**: "Account created. It is the first hub admin." Running the command again says that there already is one.

## 3. Try the stories (`identity/Identity.Api/Identity.Api.http`)

| Do | Expect |
| --- | --- |
| Sign in, then `/me` | `roles` shows `hub: Admin` |
| Open Conference's question list with that token | 403: no role in Conference (US3-8) |
| Give yourself `Host` in Conference, renew, open the list again | 200 |
| Use the old refresh token a second time | 401, and the new one stops working too (US1-5) |
| Create an account, turn it off, sign in as that person | 401 with the same message as a wrong password |
| Turn off your own account while you are the only hub admin | 409 `Accounts.LastHubAdmin` |
| Create a reset code for an account and use it twice | 204, then 400 |
| Request a reset for your own email | 202, and the code appears in identity's console log (US5-7) |

## 4. Check that Conference doesn't need identity

1. Sign in, then stop the identity service.
2. Use Conference with the token. **Expect**: it works until the token's 15 minutes are over (SC-006).
3. As an Admin, open the speaker list. **Expect**: 503 `Speakers.Unavailable` within 20 seconds.
4. As a Speaker, start an upload. **Expect**: it works.

## 5. Check that no data of Conference changes

```powershell
dotnet ef migrations script --idempotent --project apps/conference/Conference.Infrastructure --startup-project apps/conference/Conference.Api --output new.sql
```

**Expect**: compared with the script from `main` before the switch, the only addition is the history entry for
`StopUsingUserTables`. There is no `DROP`. Delete `new.sql` afterwards.

## 6. Set up identity's hosting (owner, once)

One stage at a time. Never paste a connection string, password or private key into a chat, an issue or a screenshot.

Open Render's form for the new service (step 4) before steps 2 and 3, and paste each value as soon as a script copies it. The
scripts save nothing and clear the clipboard at the end, so a value that wasn't pasted has to be made again.

1. **Database**: run `identity/tools/Initialize-IdentityDatabase.ps1`. It creates the database `identity` and the roles
   `identity_app` and `conference_app` on the `conference-hub` branch, and checks that each role is refused by the other
   database. The string it asks for must have the role that runs the migrations. Use the same role for the secret in step 5.
2. **Password**: when the script asks for a role, type `identity_app`. Reset its password in Neon. The reset window
   shows only the password, so close it and copy the whole string from the Connect window. The script checks it and copies it in
   Render's format, for step 4. The password of `conference_app` comes in step 8.
3. **Keys**: run `identity/tools/New-SigningKey.ps1`. It puts the private key, then the public key, on the clipboard.
4. **Render**: create a free web service from the repository with Dockerfile `identity/Identity.Api/Dockerfile`, auto-deploy
   off and health check `/health`. Fill in the settings from [contracts/configuration.md](contracts/configuration.md).
5. **GitHub**: create the environment `identity-hub` for tags `identity-migrate-*`, with its two secrets and one variable. GitHub
   starts a new deployment rule as type Branch: change that to Tag, or the release is refused.
6. **Required checks**: see that the three `Identity –` checks are in the ruleset. They were added when `identity/sign-in` was
   merged.

## 7. Release identity and move the accounts

1. Review the artifact `identity-migration-script` of the `main` commit, then push the tag `identity-migrate-<date>`.
   **Expect**: the workflow is green and `/health` reports the commit.
2. Run `identity/tools/Move-ConferenceAccounts.ps1`. **Expect**: `skipped` is 0 and `read` equals `added`, with 0 differences.
3. Run it again. **Expect**: `added` is 0.
4. Run `identity/tools/Add-FirstHubAdmin.ps1` with your own username.
5. Sign in to identity with the password you use in Conference. **Expect**: `/me` shows your Conference role and `hub: Admin`.

## 8. Release Conference

1. On Render, add `HubToken__Issuer`, `HubToken__PublicKeys__0` and `Identity__BaseUrl` to Conference. Leave the old settings.
2. Push the tag `conference-migrate-<date>`. **Expect**: one migration, `StopUsingUserTables`, which changes nothing.
3. Run the walkthrough with both addresses. **Expect**: `0 failed`.

   ```powershell
   powershell -ExecutionPolicy Bypass -File apps/conference/tools/Test-Walkthrough.ps1 -Api <conference address> -Identity <identity address>
   ```

4. Switch Conference's `ConnectionStrings__Default` to the role `conference_app`, and run the walkthrough again. To get its
   string, run `identity/tools/Initialize-IdentityDatabase.ps1` once more and type `conference_app`.
5. When both runs passed, delete `Auth__SigningKey` from Conference on Render.

**Going back**: before step 5, set the old connection string again and release the previous commit with a new
`conference-migrate-*` tag. Its own user tables are still there.

## 9. Final checks

| Check | Expect |
| --- | --- |
| Sign in to identity after 20 minutes without traffic | Works, in under 90 seconds (SC-007) |
| Use a token from the testing service on the old service, and the other way around | 401 both ways (FR-028) |
| Turn off a walkthrough account and wait 16 minutes | Its open token, its live connection and its renewal are all refused (SC-005) |
| Old service, old repository, production data | Not changed (SC-010) |
