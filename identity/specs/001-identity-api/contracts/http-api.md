# Contract: HTTP addresses

**Feature**: [../spec.md](../spec.md) | Research R4, R9, R12

Errors are `ProblemDetails` with a `code`, as everywhere in the hub. Invalid input is 400 with the list of fields.

## Identity: sign-in and password

Base address `/api/identity/auth`. Requests and answers are the same as Conference's today, except where noted.

| Method | Path | Who | Answer |
| --- | --- | --- | --- |
| POST | `/login` | Anyone | 200 with access token, refresh token and their end times. 401 `Auth.InvalidCredentials` for every refusal |
| POST | `/refresh-token` | Anyone with a refresh token | 200 with new tokens. 401 `Auth.InvalidRefreshToken` |
| POST | `/logout` | Anyone with a refresh token | 204, also for an unknown token |
| GET | `/me` | Signed in | 200, see below |
| POST | `/change-password` | Signed in | 204. 400 wrong or unchanged password. 429 while locked |
| POST | `/forgot-password` | Anyone | 202, always |
| POST | `/reset-password` | Anyone with a code | 204. 400 `Auth.InvalidResetCode` |

`/me` returns `roles` instead of `accessLevel`:

```json
{ "id": "…", "firstName": "Ana", "lastName": "Cruz", "email": "ana@example.com", "username": "ana",
  "roles": { "hub": "Admin", "conference": "Host" } }
```

The anonymous addresses are the ones needed to get a session, end one, or recover a password.

## Identity: accounts and roles

Hub admins only: 401 when not signed in, 403 for everyone else.

| Method | Path | Body | Answer |
| --- | --- | --- | --- |
| GET | `/api/identity/apps` | | 200: every app with its roles |
| GET | `/api/identity/accounts` | | 200: every account, sorted by last then first name |
| POST | `/api/identity/accounts` | names, email, username, password, `roles` as in `/me` | 201 with the account. 409 `Auth.EmailInUse` or `Auth.UsernameTaken` |
| PUT | `/api/identity/accounts/{id}/roles/{app}` | `{ "role": "Host" }` | 200 with the account. Replaces the role in that app |
| DELETE | `/api/identity/accounts/{id}/roles/{app}` | | 200 with the account, also when there was no role |
| PUT | `/api/identity/accounts/{id}/active` | `{ "isActive": false }` | 200 with the account |
| POST | `/api/identity/accounts/{id}/reset-code` | | 201 `{ "code": "…", "expiresAt": "…" }`, sent with `Cache-Control: no-store` |

An account in these answers is `/me` plus `isActive`. It never contains the password hash.

`GET /api/identity/apps` returns, sorted by name:

```json
[{ "code": "conference", "name": "Conference Ask Us",
   "roles": [{ "name": "CoHost", "displayName": "Co-Host" }] }]
```

`name` is the value to send when giving the role, and `displayName` is the one to show.

| Code | Status | When |
| --- | --- | --- |
| `Accounts.NotFound` | 404 | No account with that ID |
| `Accounts.UnknownRole` | 400 | The app doesn't exist or doesn't have that role |
| `Accounts.LastHubAdmin` | 409 | The change would leave no hub admin whose account is on |
| `Accounts.TurnedOff` | 409 | A reset code for an account that is off |
| `Accounts.ChangedByOthers` | 409 | Two hub admins changed hub admins, or the same person's role, at the same moment. Also when someone renewed their session while their account was being turned off. Nothing was saved, so try again |

## Identity: people in an app

| Method | Path | Who | Answer |
| --- | --- | --- | --- |
| GET | `/api/identity/apps/{app}/people?role={role}` | Anyone with a role in `{app}` | 200 `[{ "id", "firstName", "lastName" }]`, sorted by last then first name. 403 `Apps.NoAccess` without a role in that app |

`role` is required, and one the app doesn't have gives 400 `Accounts.UnknownRole`. Accounts that are off are left out.

Being a hub admin isn't a role in `{app}`, so it isn't enough. An app that doesn't exist gives the same 403, so nobody learns
which apps there are.

## Identity: health

`GET /health`, anonymous. Doesn't touch the database. Reports the running commit in `X-App-Commit`.

## Conference: what changes

| Address | Change |
| --- | --- |
| `/api/conference/auth/*` (8 addresses) | Removed: 404 |
| `GET /api/conference/presentations/speakers` | Same answer. New: 503 `Speakers.Unavailable` when identity doesn't answer |
| `POST /api/conference/presentations/uploads` | Same. The new 503 only for an Admin uploading for a speaker |
| `/hubs/conference/*` | The connection closes when its token expires; connect again with a new one (R10) |
| Everything else | Unchanged |
