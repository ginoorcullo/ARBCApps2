-- Conference's four account tables, as its migrations leave them, for MoveConferenceAccountsTests. Written out here, because
-- identity never uses Conference's projects.
--
-- One difference: "AccessId" doesn't refer to reference."Access", so a test can store a level that identity doesn't know.

CREATE COLLATION case_insensitive (provider = icu, locale = 'und-u-ks-level2', deterministic = false);

CREATE SCHEMA users;

CREATE TABLE users."User" (
    "Id" uuid NOT NULL,
    "FirstName" character varying(50) NOT NULL,
    "LastName" character varying(50) NOT NULL,
    "Email" character varying(254) COLLATE case_insensitive NOT NULL,
    "Username" character varying(50) COLLATE case_insensitive NOT NULL,
    "AccessId" integer NOT NULL,
    "CreatedBy" uuid NOT NULL,
    "CreatedDate" timestamp with time zone NOT NULL,
    "UpdatedBy" uuid NOT NULL,
    "UpdatedDate" timestamp with time zone NOT NULL,
    "FailedSignInCount" integer NOT NULL DEFAULT 0,
    "LockoutEndsAt" timestamp with time zone,
    CONSTRAINT "PK_User" PRIMARY KEY ("Id"),
    CONSTRAINT "CK_User_FailedSignInCount" CHECK ("FailedSignInCount" >= 0)
);

CREATE UNIQUE INDEX "IX_User_Email" ON users."User" ("Email");
CREATE UNIQUE INDEX "IX_User_Username" ON users."User" ("Username");

CREATE TABLE users."UserDetails" (
    "UserId" uuid NOT NULL,
    "Password" text NOT NULL,
    "CreatedBy" uuid NOT NULL,
    "CreatedDate" timestamp with time zone NOT NULL,
    "UpdatedBy" uuid NOT NULL,
    "UpdatedDate" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_UserDetails" PRIMARY KEY ("UserId"),
    CONSTRAINT "FK_UserDetails_User_UserId" FOREIGN KEY ("UserId") REFERENCES users."User" ("Id") ON DELETE CASCADE
);

CREATE TABLE users."RefreshToken" (
    "Id" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "SessionId" uuid NOT NULL,
    "TokenHash" character varying(64) NOT NULL,
    "ExpiresAt" timestamp with time zone NOT NULL,
    "UsedAt" timestamp with time zone,
    "RevokedAt" timestamp with time zone,
    "ReplacedByTokenId" uuid,
    "CreatedBy" uuid NOT NULL,
    "CreatedDate" timestamp with time zone NOT NULL,
    "UpdatedBy" uuid NOT NULL,
    "UpdatedDate" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_RefreshToken" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_RefreshToken_User_UserId" FOREIGN KEY ("UserId") REFERENCES users."User" ("Id") ON DELETE CASCADE
);

CREATE TABLE users."PasswordResetCode" (
    "Id" uuid NOT NULL,
    "UserId" uuid NOT NULL,
    "CodeHash" character varying(64) NOT NULL,
    "ExpiresAt" timestamp with time zone NOT NULL,
    "UsedAt" timestamp with time zone,
    "CancelledAt" timestamp with time zone,
    "CreatedBy" uuid NOT NULL,
    "CreatedDate" timestamp with time zone NOT NULL,
    "UpdatedBy" uuid NOT NULL,
    "UpdatedDate" timestamp with time zone NOT NULL,
    CONSTRAINT "PK_PasswordResetCode" PRIMARY KEY ("Id"),
    CONSTRAINT "FK_PasswordResetCode_User_UserId" FOREIGN KEY ("UserId") REFERENCES users."User" ("Id") ON DELETE CASCADE
);
