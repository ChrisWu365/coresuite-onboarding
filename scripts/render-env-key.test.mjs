// Slice 44 fix, AC-09.13: the DATA_ENCRYPTION_KEY format, checked by the deploy and by test-server.yml's early --check
// (scripts/render-env.mjs). Split from render-env.test.mjs to keep both files under 250 lines.
import { describe, it } from 'node:test';
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { randomBytes } from 'node:crypto';
import { fileURLToPath } from 'node:url';
import { validateSecrets } from './render-env.mjs';

const SCRIPT = fileURLToPath(new URL('./render-env.mjs', import.meta.url));

const valid = () => ({
  DOMAIN: 'hr.example.com',
  POSTGRES_PASSWORD: 'pg-secret',
  POSTGRES_APP_PASSWORD: 'app-role-secret',
  ADMIN_EMAIL: 'admin@example.com',
  ADMIN_PASSWORD: 'Aa1!admin',
  DATA_ENCRYPTION_KEY: 'a2V5LWtleS1rZXkta2V5LWtleS1rZXkta2V5LWtleS0=',
  GRAFANA_ADMIN_PASSWORD: 'grafana-secret',
  IMAGE_REPO: 'ghcr.io/owner/repo',
  IMAGE_TAG: 'abc123',
});

describe('DATA_ENCRYPTION_KEY format', () => {
  // The api refuses to start without a base64-encoded 32-byte key; the deploy must stop before the server is touched,
  // not after the api has been replaced by one that crash-loops (test server, 2026-12-24).
  for (const bad of ['not-base64!', 'a2V5LWtleS1rZXk=', 'a2V5LWtleS1rZXkta2V5LWtleS1rZXkta2V5LWtleS1rZXkt', 'a2V5LWtleS1rZXkta2V5LWtleS1rZXkta2V5LWtleS0', ' a2V5LWtleS1rZXkta2V5LWtleS1rZXkta2V5LWtleS0=']) {
    it(`AC-09.13 rejects a DATA_ENCRYPTION_KEY that is not base64 of 32 bytes (${bad.length} characters), never echoing it`, () => {
      const errors = validateSecrets({ ...valid(), DATA_ENCRYPTION_KEY: bad });
      assert.deepEqual(errors, ['DATA_ENCRYPTION_KEY must be a base64-encoded 32-byte key, as `openssl rand -base64 32` prints it.']);
    });
  }

  it('AC-09.13 accepts any key `openssl rand -base64 32` can print, including + and /', () => {
    for (const key of [`${'ab+/'.repeat(10)}abc=`, ...Array.from({ length: 50 }, () => randomBytes(32).toString('base64'))]) {
      assert.deepEqual(validateSecrets({ ...valid(), DATA_ENCRYPTION_KEY: key }), []);
    }
  });

  it('AC-09.13 AC-44.9 the early check leaves out what only the deploy job has, and keeps every format rule', () => {
    const { DOMAIN: _d, IMAGE_REPO: _r, IMAGE_TAG: _t, ...secrets } = valid();
    assert.deepEqual(validateSecrets(secrets, { early: true }), []);
    assert.deepEqual(validateSecrets({ ...secrets, DATA_ENCRYPTION_KEY: 'short=' }, { early: true }), [
      'DATA_ENCRYPTION_KEY must be a base64-encoded 32-byte key, as `openssl rand -base64 32` prints it.',
    ]);
    assert.deepEqual(validateSecrets({ ...secrets, POSTGRES_APP_PASSWORD: secrets.POSTGRES_PASSWORD }, { early: true }), [
      'POSTGRES_APP_PASSWORD must differ from POSTGRES_PASSWORD.',
    ]);
    assert.match(validateSecrets({ ...secrets, ADMIN_EMAIL: '' }, { early: true })[0], /^ADMIN_EMAIL is missing or empty/);
  });

  it('AC-09.13 AC-44.9 --check prints no payload and exits 1 on a problem', () => {
    const { DOMAIN: _d, IMAGE_REPO: _r, IMAGE_TAG: _t, ...secrets } = valid();
    const run = (env) => spawnSync(process.execPath, [SCRIPT, '--check'], { env: { PATH: process.env.PATH, ...env }, encoding: 'utf8' });
    const ok = run(secrets);
    assert.equal(ok.status, 0);
    assert.equal(ok.stdout, '');
    const bad = run({ ...secrets, DATA_ENCRYPTION_KEY: 'short=' });
    assert.equal(bad.status, 1);
    assert.equal(bad.stdout, '');
    assert.match(bad.stderr, /::error::DATA_ENCRYPTION_KEY must be a base64-encoded 32-byte key/);
    assert.ok(!bad.stderr.includes('short='));
  });
});
