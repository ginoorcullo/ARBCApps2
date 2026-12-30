# Data model: Common libraries for every hub API

**Feature**: [spec.md](spec.md) | Research [R3, R6](research.md)

**Nothing stored changes**: no table, column, constraint or migration. This page describes the types that move, because every
API's data will follow them.

## Audit details (`AuditableEntity`, in `Shared.Domain`)

The base class of every stored entity. Each entity's table carries the four columns.

| Field | Type | Set when |
| --- | --- | --- |
| `CreatedBy` | `Guid` | Insert only |
| `CreatedDate` | `DateTime`, UTC | Insert only |
| `UpdatedBy` | `Guid` | Insert and every update |
| `UpdatedDate` | `DateTime`, UTC | Insert and every update |

Rules, all unchanged:

- Only `AuditInterceptor` sets them; domain code can't, because the setters are private.
- An update never changes the created values, even if code tries to.
- All four are required, and there is no foreign key to a user table: the ID may be the system identity, and later users will
  live in another service.

## System identity (`SystemIdentity`, in `Shared.Domain`)

The reserved ID `00000000-0000-0000-0000-000000000001`, recorded when no signed-in user made the change. No user row exists
for it. **The value must never change**: existing rows and seed data use it.

## Outcome (`Result`, `Result<T>`, `Error`, `ErrorType`, in `Shared.Domain`)

Never stored.

- `Result` is a success with `Error.None`, or a failure with a real error. Any other combination throws, because it is a
  programmer error.
- `Result<T>.Value` can only be read on a success.
- `Error` has a stable `Code` (`Area.Name`), a `Message`, a `Type`, and optionally `FieldErrors` (field name → messages).

| `ErrorType` | HTTP status, set only by `Shared.Api` |
| --- | --- |
| `Validation` (default) | 400 |
| `Unauthorized` | 401 |
| `Forbidden` | 403 |
| `NotFound` | 404 |
| `Conflict` | 409 |
| `TooManyRequests` | 429 |
| `Unavailable` | 503 |
