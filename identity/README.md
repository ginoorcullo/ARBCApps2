# identity

The Identity API: sign-in, rotating refresh tokens, lockout, password reset and user management, with roles per app.

It is the only service that issues tokens. It signs access tokens with a private key (RS256); every app API validates them with the public key.

Planned projects: `Identity.Domain`, `Identity.Application`, `Identity.Infrastructure`, `Identity.Api`, plus tests. The starting point is the auth feature from Conference Ask Us in the old ARBCApps repo.
