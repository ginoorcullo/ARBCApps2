-- Gives identity a database of its own, and each service a login that can't open the other one's database:
--
--   identity_app    reads and writes rows in schema identity
--   conference_app  reads and writes rows in schema question, and reads the question statuses
--
-- Neither can create, change or drop a table. Migrations keep using the branch's own role.
--
-- Run it with psql, in Conference's database, as the role that owns it and that runs the migrations. Rights to later tables only
-- follow for tables which that same role creates. Initialize-IdentityDatabase.ps1 checks this first, and then runs the file.
--
-- `identity_app_password` and `conference_app_password` are only used for a role that doesn't exist yet. Running the file again
-- keeps the passwords, and gives back any right that is missing.
--
-- Reasons: identity/specs/001-identity-api/research.md R6

\set ON_ERROR_STOP on
\set QUIET on

-- Without this, psql can repeat a line that failed, password included.
\set VERBOSITY terse

-- ---- The two roles, and Conference's database -----------------------------------------------------------------------

BEGIN;

SELECT
    NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'identity_app') AS identity_app_is_new,
    NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'conference_app') AS conference_app_is_new
\gset

\if :identity_app_is_new
    CREATE ROLE identity_app LOGIN PASSWORD :'identity_app_password';
\endif
\if :conference_app_is_new
    CREATE ROLE conference_app LOGIN PASSWORD :'conference_app_password';
\endif

-- A role made in Neon's console belongs to a group that can read every database, and nothing below could take that away.
DO $$
DECLARE
    too_powerful text;
BEGIN
    SELECT string_agg(r.rolname, ', ' ORDER BY r.rolname) INTO too_powerful
    FROM pg_roles AS r
    WHERE r.rolname IN ('identity_app', 'conference_app')
        AND (r.rolsuper OR r.rolcreaterole OR r.rolcreatedb OR r.rolreplication OR r.rolbypassrls
            OR EXISTS (SELECT FROM pg_auth_members AS m WHERE m.member = r.oid));
    IF too_powerful IS NOT NULL THEN
        RAISE EXCEPTION 'Nothing was changed. Not a limited role: %. Was it made in Neon''s console? Delete it there and run this again.',
            too_powerful;
    END IF;
END
$$;

-- Unless it is taken away, every role may connect to every database.
REVOKE ALL ON DATABASE :"DBNAME" FROM PUBLIC, identity_app;
GRANT CONNECT ON DATABASE :"DBNAME" TO conference_app;

GRANT USAGE ON SCHEMA question, reference TO conference_app;
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA question TO conference_app;
ALTER DEFAULT PRIVILEGES IN SCHEMA question GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO conference_app;
GRANT SELECT ON reference."QuestionStatus" TO conference_app;

COMMIT;

-- ---- Identity's database --------------------------------------------------------------------------------------------

-- PostgreSQL has no CREATE DATABASE IF NOT EXISTS, and can't create one inside a transaction.
SELECT 'CREATE DATABASE identity' WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'identity')
\gexec

\connect identity

BEGIN;

-- No message when the schema is already there. Warnings, such as a right that can't be given, still show.
SET LOCAL client_min_messages = warning;

REVOKE ALL ON DATABASE identity FROM PUBLIC, conference_app;
GRANT CONNECT ON DATABASE identity TO identity_app;

-- Before the first migration, so that its tables get these rights too. The migration doesn't mind that the schema exists.
CREATE SCHEMA IF NOT EXISTS identity;
GRANT USAGE ON SCHEMA identity TO identity_app;
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA identity TO identity_app;
ALTER DEFAULT PRIVILEGES IN SCHEMA identity GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO identity_app;

COMMIT;
