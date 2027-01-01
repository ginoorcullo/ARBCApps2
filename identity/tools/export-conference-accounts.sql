-- Reads every Conference account, for move-conference-accounts.sql. It changes nothing.
--
-- The output has password hashes in it. Send it straight into the other file, never to a screen or a file on disk:
--
--   psql <conference> -X -f export-conference-accounts.sql |
--     psql <identity> -X -v expected=<number of accounts> -f move-conference-accounts.sql
--
-- Rules: identity/specs/001-identity-api/contracts/account-move.md

\set ON_ERROR_STOP on

-- The other file expects exactly these columns, in this order.
COPY (
    SELECT
        u."FirstName",
        u."LastName",
        u."Email",
        u."Username",
        u."AccessId",
        u."CreatedBy",
        u."CreatedDate",
        u."UpdatedBy",
        u."UpdatedDate",
        d."Password",
        d."CreatedBy",
        d."CreatedDate",
        d."UpdatedBy",
        d."UpdatedDate",
        -- Last on purpose. When the connection breaks inside the last line, half an ID is refused, and so is the whole move.
        -- Half a date could pass as another date.
        u."Id"
    FROM users."User" AS u
    -- LEFT, so an account without a password is reported by the other file instead of missing without a word.
    LEFT JOIN users."UserDetails" AS d ON d."UserId" = u."Id"
    ORDER BY u."Id"
) TO STDOUT;
