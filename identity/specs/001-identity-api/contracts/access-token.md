# Contract: The hub's access token

**Feature**: [../spec.md](../spec.md) (FR-010, FR-013, FR-024 to FR-029) | Research R1 to R4

Identity writes this token and every app reads it. Adding a claim is safe. Renaming or removing one breaks every app.

## Header

| Field | Value |
| --- | --- |
| `alg` | `RS256`. Nothing else is accepted |
| `kid` | The signing key's thumbprint (RFC 7638), calculated from the key on both sides |

## Claims

| Claim | Example | Meaning |
| --- | --- | --- |
| `iss` | `arbc-hub-test` | Which hub made it. Differs between local, testing and production |
| `aud` | `arbc-hub` | The same for every app |
| `sub` | a GUID | The account's ID. Used for "created by" |
| `sid` | a GUID | The session's ID |
| `unique_name` | `ana` | Username |
| `name` | `Ana Cruz` | First and last name |
| `role.<app>` | `role.conference`: `Host` | The person's role in that app. **Missing when they have none** |
| `iat`, `nbf`, `exp` | | Valid for 15 minutes from issue |
| `jti` | a GUID | Unique per token |

The names are constants in `Shared.Domain.HubClaims`.

## How an API must check it

`AddHubAuthentication(configuration, "<app>")` in `Shared.Api` does all of this:

- The signature matches one of `HubToken:PublicKeys`, with RS256 only.
- The issuer is `HubToken:Issuer`, and the audience is `arbc-hub`.
- It hasn't expired, with 30 seconds of tolerance.
- The role comes from `role.<app>` only.

| Situation | Answer |
| --- | --- |
| No token, or a token that fails a check | 401 |
| Valid token, but no role or not the right role in this app | 403 |
| A role this app doesn't know | Treated as no role: 403 |
