-- Resets two-factor sign-in for the platform administrator's own account when they lost both their phone and their recovery codes (slice 32).
-- Every other account is reset on the company's platform page (slice 42), which refuses the administrator's own account.
-- Run it on the server as described in deploy/README.md, "Reset the platform administrator's own two-factor sign-in".
-- Check who is asking first: this lets anyone who knows the account's password set up a new phone.
-- Two-factor stays required: the next sign-in asks for the password and then for a new set-up.
-- Safe to repeat. An unknown email changes nothing and the last query returns no row.
BEGIN;

CREATE TEMP TABLE reset_account ON COMMIT DROP AS
SELECT "Id" AS id FROM identity."AspNetUsers" WHERE "NormalizedEmail" = upper(:'email');

-- The authenticator key and the recovery codes, as ASP.NET Core Identity's user store names them.
DELETE FROM identity."AspNetUserTokens"
WHERE "UserId" IN (SELECT id FROM reset_account)
  AND "LoginProvider" = '[AspNetUserStore]' AND "Name" IN ('AuthenticatorKey', 'RecoveryCodes');

DELETE FROM identity.authenticator_steps WHERE user_id IN (SELECT id FROM reset_account);

-- A new security stamp ends every sign-in cookie and trusted browser of the account.
UPDATE identity."AspNetUsers"
SET "TwoFactorEnabled" = false, "SecurityStamp" = upper(replace(gen_random_uuid()::text, '-', '')),
    "ConcurrencyStamp" = gen_random_uuid()::text
WHERE "Id" IN (SELECT id FROM reset_account);

-- Refresh tokens and authorizations can no longer be redeemed.
UPDATE identity."OpenIddictTokens" SET "Status" = 'revoked'
WHERE "Subject" IN (SELECT id::text FROM reset_account) AND "Status" <> 'revoked';
UPDATE identity."OpenIddictAuthorizations" SET "Status" = 'revoked'
WHERE "Subject" IN (SELECT id::text FROM reset_account) AND "Status" <> 'revoked';

INSERT INTO identity.audit_logs (id, user_id, action, occurred_at)
SELECT gen_random_uuid(), id, 'TwoFactorReset', now() FROM reset_account;

SELECT account."Email" AS reset_account, account."TwoFactorEnabled" AS two_factor_on
FROM identity."AspNetUsers" account
WHERE account."Id" IN (SELECT id FROM reset_account);

COMMIT;
