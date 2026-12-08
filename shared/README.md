# shared

.NET libraries used by `identity/` and every app API, such as:

- `Result` / `Error` (the Result pattern)
- JWT validation setup for app APIs
- the EF Core audit interceptor
- the MediatR `ValidationBehavior`
- common startup and configuration checks

No app-specific business rules belong here. A change in `shared/` rebuilds and tests every API.
