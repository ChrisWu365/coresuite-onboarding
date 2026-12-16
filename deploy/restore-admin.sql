-- Gives an existing account the administrator right and its membership of the first tenant back (AC-29.38).
-- Run it on the server as described in deploy/README.md, "Restore an administrator's rights".
-- Safe to repeat. It creates no account: an unknown email changes nothing and the last query returns no row.
BEGIN;

INSERT INTO identity."AspNetUserRoles" ("UserId", "RoleId")
SELECT account."Id", admin_role."Id"
FROM identity."AspNetUsers" account
CROSS JOIN identity."AspNetRoles" admin_role
WHERE account."NormalizedEmail" = upper(:'email') AND admin_role."NormalizedName" = 'ADMIN'
ON CONFLICT DO NOTHING;

INSERT INTO identity.tenant_members (tenant_id, user_id, created_at)
SELECT '0197f3a0-0000-7000-8000-000000000001', account."Id", now()
FROM identity."AspNetUsers" account
WHERE account."NormalizedEmail" = upper(:'email')
ON CONFLICT DO NOTHING;

SELECT account."Email" AS restored_account, tenant.name AS tenant
FROM identity."AspNetUsers" account
JOIN identity.tenant_members member ON member.user_id = account."Id"
JOIN identity.tenants tenant ON tenant.id = member.tenant_id
WHERE account."NormalizedEmail" = upper(:'email') AND tenant.id = '0197f3a0-0000-7000-8000-000000000001';

COMMIT;
