-- Adds Conference's accounts to identity: all of them, or none when there is any problem. An account that is already in
-- identity is skipped, so running it again adds only what is missing.
--
-- The accounts arrive on standard input, from export-conference-accounts.sql. That file shows the whole command.
-- `expected` is the number of accounts that Conference had just before. Without it, nothing is moved.
--
-- It prints how many accounts were read, added and skipped, or why it stopped. It never prints a name, an email or a password
-- hash, only account IDs.
--
-- Rules: identity/specs/001-identity-api/contracts/account-move.md

\set ON_ERROR_STOP on
\set QUIET on

-- PostgreSQL adds details to its error messages, and these can quote a whole row, password hash included.
\set VERBOSITY terse

BEGIN;

-- ---- Read the accounts ----------------------------------------------------------------------------------------------

CREATE TEMP TABLE incoming (
    "FirstName" text,
    "LastName" text,
    "Email" text,
    "Username" text,
    "AccessId" integer,
    "CreatedBy" uuid,
    "CreatedDate" timestamptz,
    "UpdatedBy" uuid,
    "UpdatedDate" timestamptz,
    "Password" text,
    "PasswordCreatedBy" uuid,
    "PasswordCreatedDate" timestamptz,
    "PasswordUpdatedBy" uuid,
    "PasswordUpdatedDate" timestamptz,
    "Id" uuid
) ON COMMIT DROP;

-- pstdin is what this psql receives. Plain stdin would mean the next lines of this file.
\copy incoming FROM pstdin

CREATE TEMP TABLE new_account ON COMMIT DROP AS
SELECT i.*
FROM incoming AS i
WHERE NOT EXISTS (SELECT FROM identity."User" AS u WHERE u."Id" = i."Id");

-- Conference's access levels, and the role that each one becomes. A guest gets no role. Nothing here makes anyone a hub admin.
CREATE TEMP TABLE access_level ("AccessId" integer, "RoleName" text) ON COMMIT DROP;
INSERT INTO access_level VALUES (1, 'Admin'), (2, 'Host'), (3, NULL), (4, 'CoHost'), (5, 'Speaker');

-- ---- Stop when anything is wrong ------------------------------------------------------------------------------------

CREATE TEMP TABLE problem ON COMMIT DROP AS
SELECT format('%s accounts arrived, but Conference has %s.', count(*), :'expected'::integer) AS reason
FROM incoming
HAVING count(*) <> :'expected'::integer
UNION ALL
-- identity's columns ignore letter case, so "Ana" and "ana" are the same here too.
SELECT format('Account %s: its email is already used in identity by account %s.', a."Id", u."Id")
FROM new_account AS a
JOIN identity."User" AS u ON u."Email" = a."Email"
UNION ALL
SELECT format('Account %s: its username is already used in identity by account %s.', a."Id", u."Id")
FROM new_account AS a
JOIN identity."User" AS u ON u."Username" = a."Username"
UNION ALL
SELECT format('Account %s: its access level %s is unknown.', a."Id", a."AccessId")
FROM new_account AS a
WHERE NOT EXISTS (SELECT FROM access_level AS l WHERE l."AccessId" = a."AccessId")
UNION ALL
SELECT format('Account %s: it has no password in Conference.', a."Id")
FROM new_account AS a
WHERE a."Password" IS NULL;

-- An error, not only a message, so the transaction is cancelled and psql reports a failure to whoever started it.
DO $$
BEGIN
    IF EXISTS (SELECT FROM problem) THEN
        RAISE EXCEPTION USING MESSAGE =
            'Nothing was moved.' || (SELECT string_agg(E'\n' || reason, '' ORDER BY reason) FROM problem);
    END IF;
END
$$;

-- ---- Add the accounts -----------------------------------------------------------------------------------------------

-- Every account starts turned on and unlocked. Sessions, reset codes and failed attempts stay behind.
INSERT INTO identity."User" (
    "Id", "FirstName", "LastName", "Email", "Username", "IsActive", "FailedSignInCount", "LockoutEndsAt",
    "CreatedBy", "CreatedDate", "UpdatedBy", "UpdatedDate")
SELECT
    "Id", "FirstName", "LastName", "Email", "Username", true, 0, NULL,
    "CreatedBy", "CreatedDate", "UpdatedBy", "UpdatedDate"
FROM new_account;

INSERT INTO identity."UserDetails" ("UserId", "Password", "CreatedBy", "CreatedDate", "UpdatedBy", "UpdatedDate")
SELECT "Id", "Password", "PasswordCreatedBy", "PasswordCreatedDate", "PasswordUpdatedBy", "PasswordUpdatedDate"
FROM new_account;

-- In Conference, the access level was part of the account, so the role gets the account's audit values.
INSERT INTO identity."UserAppRole" ("UserId", "AppCode", "RoleName", "CreatedBy", "CreatedDate", "UpdatedBy", "UpdatedDate")
SELECT a."Id", 'conference', l."RoleName", a."CreatedBy", a."CreatedDate", a."UpdatedBy", a."UpdatedDate"
FROM new_account AS a
JOIN access_level AS l ON l."AccessId" = a."AccessId"
WHERE l."RoleName" IS NOT NULL;

-- ---- Report ---------------------------------------------------------------------------------------------------------

SELECT
    (SELECT count(*) FROM incoming) AS read,
    (SELECT count(*) FROM new_account) AS added,
    (SELECT count(*) FROM incoming) - (SELECT count(*) FROM new_account) AS skipped
\gset

COMMIT;

-- After the commit, so these numbers are never shown for a move that failed at the last moment.
\echo read=:read added=:added skipped=:skipped
