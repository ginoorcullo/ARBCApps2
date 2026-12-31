# Data Model: One sign-in for the whole hub

**Feature**: [spec.md](spec.md) | **Plan**: [plan.md](plan.md) | **Date**: 2027-01-01

## Identity's database

Database `identity`, schema `identity`. Every table has the audit columns `CreatedBy`, `CreatedDate`, `UpdatedBy` and
`UpdatedDate` (FR-042), filled by the shared audit step.

```text
App 1──n AppRole 1──n UserAppRole n──1 User 1──1 UserDetails
                                       User 1──n RefreshToken
                                       User 1──n PasswordResetCode
```

### App

| Column | Type | Rules |
| --- | --- | --- |
| `Code` | varchar(30) | Key. Lowercase letters, digits and `-`. Part of the token's claim name |
| `Name` | varchar(50) | Shown to people |
| `Version` | int | Raised when a hub admin is taken away (R4). Detects two changes at the same moment |

### AppRole

| Column | Type | Rules |
| --- | --- | --- |
| `AppCode` + `Name` | varchar(30) each | Key. `Name` is the value written in the token |
| `DisplayName` | varchar(50) | Shown to people |

Rows added by the first migration:

| App | Roles (`Name`) |
| --- | --- |
| `hub` "ARBC Apps Hub" | `Admin` |
| `conference` "Conference Ask Us" | `Admin`, `Host`, `CoHost` ("Co-Host"), `Speaker` |

### User

As in Conference today, without the access level and with `IsActive`.

| Column | Type | Rules |
| --- | --- | --- |
| `Id` | uuid | Key. Version 7 for new accounts; moved accounts keep theirs. Never changes |
| `FirstName`, `LastName` | varchar(50) | Required |
| `Email` | varchar(254) | Required, contains `@`. Unique, ignoring letter case |
| `Username` | varchar(50) | Required. Unique, ignoring letter case |
| `IsActive` | boolean | `true` for new accounts |
| `FailedSignInCount` | int | 0 or more |
| `LockoutEndsAt` | timestamptz, null | Set after 5 failures in a row |

### UserDetails

`UserId` (key, refers to `User`) and `Password` (the hash). A table of its own, so listing accounts never reads it.

### UserAppRole

| Column | Type | Rules |
| --- | --- | --- |
| `UserId` + `AppCode` | uuid, varchar(30) | Key, so at most one role per app |
| `RoleName` | varchar(30) | Together with `AppCode` refers to `AppRole` |

### RefreshToken

Unchanged from Conference: `Id`, `UserId`, `SessionId`, `TokenHash` (unique), `ExpiresAt`, `UsedAt`, `RevokedAt`,
`ReplacedByTokenId`, and PostgreSQL's row version against two uses at once. New: an index on `ExpiresAt` for the clean-up (R11).

### PasswordResetCode

Unchanged from Conference, plus `RequestedByAdmin` (boolean), because codes created by a hub admin don't count toward the 3 per
hour (FR-018). Who created it is in `CreatedBy`.

## Rules in the domain

| Rule | Where |
| --- | --- |
| Names, email and username: required, trimmed, length | `User.Create` |
| Five failures lock the account for 15 minutes | `User.RecordFailedSignIn` |
| Only a role that exists for the app can be given; giving a second one replaces the first | `User.GiveRole(AppRole)` |
| An account that is off can't sign in, renew, or get a reset code. A lockout blocks signing in, but not renewing, as today | `User.CanSignIn(now)` and `User.IsActive`, checked by the handlers |
| The last hub admin whose account is on can't be turned off or lose the role | `HubAdminRule`, with the count from the repository and `App.Version` |
| A refresh token works once; a second use ends the session | `RefreshToken.Use`, refresh handler |
| A reset code works once, for 30 minutes | `PasswordResetCode.Use` |
| Password: 8 to 128 characters | `PasswordRules` |

## State changes

```text
Account:       on ──turn off──▶ off ──turn on──▶ on      (roles are kept; turning off ends sessions and cancels codes)
Sign-in lock:  open ──5 failures──▶ locked ──15 minutes, or a password reset──▶ open
Refresh token: usable ──use──▶ used ──used again──▶ whole session revoked
               usable ──sign out, password change or reset, account off──▶ revoked
               any ──7 days after sign-in──▶ expired ──next sign-in by anyone──▶ deleted
Reset code:    usable ──use──▶ used    usable ──newer code, account off──▶ cancelled    usable ──30 minutes──▶ expired
```

## Conference's database

| Object | After this feature |
| --- | --- |
| `users.User`, `users.UserDetails`, `users.RefreshToken`, `users.PasswordResetCode`, `reference.Access` | Stay as they are, unused. No rows change |
| `question.*`, `reference.QuestionStatus` | Unchanged. "Created by" keeps pointing to the same IDs |
| Migration history | One new entry, `StopUsingUserTables`, which changes nothing (R8) |

The `AccessId` list stays in Conference's code: it says what each role may do.
