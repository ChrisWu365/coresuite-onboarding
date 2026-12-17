-- Gives an existing account its membership of the first tenant back, with the Owner role (AC-29.38, AC-31.9).
-- Run it on the server as described in deploy/README.md, "Restore an administrator's rights".
-- Safe to repeat. It creates no account: an unknown email changes nothing and the last query returns no row.
BEGIN;

INSERT INTO identity.tenant_members (tenant_id, user_id, role_id, created_at)
SELECT owner_role.tenant_id, account."Id", owner_role.id, now()
FROM identity."AspNetUsers" account
CROSS JOIN identity.tenant_roles owner_role
WHERE account."NormalizedEmail" = upper(:'email')
  AND owner_role.tenant_id = '0197f3a0-0000-7000-8000-000000000001' AND owner_role.system_key = 'Owner'
ON CONFLICT (tenant_id, user_id) DO UPDATE SET role_id = excluded.role_id;

SELECT account."Email" AS restored_account, tenant.name AS tenant, member_role.name AS role
FROM identity."AspNetUsers" account
JOIN identity.tenant_members member ON member.user_id = account."Id"
JOIN identity.tenants tenant ON tenant.id = member.tenant_id
JOIN identity.tenant_roles member_role ON member_role.id = member.role_id
WHERE account."NormalizedEmail" = upper(:'email') AND tenant.id = '0197f3a0-0000-7000-8000-000000000001';

COMMIT;
