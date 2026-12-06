// Slice 09: validation and quoting of the production .env (scripts/render-env.mjs).
import { describe, it } from 'node:test';
import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { mkdtempSync, readFileSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { quoteEnvValue, renderPayload, validateSecrets } from './render-env.mjs';

const SCRIPT = fileURLToPath(new URL('./render-env.mjs', import.meta.url));

const valid = () => ({
  DOMAIN: 'hr.example.com',
  POSTGRES_PASSWORD: 'pg-secret',
  ADMIN_EMAIL: 'admin@example.com',
  ADMIN_PASSWORD: 'Aa1!admin',
  DATA_ENCRYPTION_KEY: 'a2V5LWtleS1rZXkta2V5LWtleS1rZXkta2V5LWtleS0=',
  IMAGE_REPO: 'ghcr.io/owner/repo',
  IMAGE_TAG: 'abc123',
});

const sha256 = (v) => createHash('sha256').update(v).digest('hex');

describe('validateSecrets', () => {
  it('AC-09.1 accepts the five required secrets without email settings', () => {
    assert.deepEqual(validateSecrets(valid()), []);
  });

  for (const name of ['DOMAIN', 'POSTGRES_PASSWORD', 'ADMIN_EMAIL', 'ADMIN_PASSWORD', 'DATA_ENCRYPTION_KEY']) {
    it(`AC-09.3 names ${name} when it is missing or empty, never a value`, () => {
      const missing = { ...valid() };
      delete missing[name];
      const empty = { ...valid(), [name]: '' };
      for (const env of [missing, empty]) {
        const errors = validateSecrets(env);
        assert.equal(errors.length, 1);
        assert.match(errors[0], new RegExp(`^${name} is missing or empty`));
        for (const v of Object.values(valid())) assert.ok(!errors[0].includes(v));
      }
    });
  }

  it('AC-09.4 accepts a Resend key with EMAIL_FROM and rejects one without', () => {
    assert.deepEqual(validateSecrets({ ...valid(), RESEND_API_KEY: 're_123', EMAIL_FROM: 'HR <hr@example.com>' }), []);
    const errors = validateSecrets({ ...valid(), RESEND_API_KEY: 're_123' });
    assert.deepEqual(errors, ['EMAIL_FROM is required when RESEND_API_KEY is set (an address on a domain verified in Resend).']);
  });

  it('AC-09.5 rejects a line break in any value', () => {
    for (const name of ['ADMIN_PASSWORD', 'RESEND_API_KEY', 'DOMAIN']) {
      for (const br of ['\n', '\r']) {
        const env = { ...valid(), EMAIL_FROM: 'a@b.c', [name]: `x${br}EVIL=1` };
        assert.ok(validateSecrets(env).includes(`${name} must not contain a line break.`), `${name} ${JSON.stringify(br)}`);
      }
    }
  });

  it("AC-09.5 rejects ';' in POSTGRES_PASSWORD", () => {
    assert.deepEqual(validateSecrets({ ...valid(), POSTGRES_PASSWORD: 'a;b' }), ["POSTGRES_PASSWORD must not contain ';'."]);
  });
});

describe('renderPayload', () => {
  it('AC-09.1 starts with the key and password hashes, then every value, image coordinates last', () => {
    const env = { ...valid(), RESEND_API_KEY: 're_1', EMAIL_FROM: 'hr@example.com' };
    const lines = renderPayload(env).split('\n');
    assert.equal(lines[0], sha256(env.DATA_ENCRYPTION_KEY));
    assert.equal(lines[1], sha256(env.POSTGRES_PASSWORD));
    assert.deepEqual(lines.slice(2).map((l) => l.split('=')[0]), [
      'DOMAIN', 'POSTGRES_PASSWORD', 'ADMIN_EMAIL', 'ADMIN_PASSWORD', 'DATA_ENCRYPTION_KEY',
      'RESEND_API_KEY', 'EMAIL_FROM', 'IMAGE_REPO', 'IMAGE_TAG', '',
    ]);
  });

  it('AC-09.4 leaves unset email settings out, so email stays off', () => {
    const body = renderPayload(valid());
    assert.ok(!body.includes('RESEND_API_KEY'));
    assert.ok(!body.includes('EMAIL_FROM'));
  });

  it('AC-09.5 quotes $, quotes, backslashes, # and = so Compose reads them back unchanged', () => {
    assert.equal(quoteEnvValue('a$b"c\\d'), '"a\\$b\\"c\\\\d"');
    const tricky = {
      ...valid(),
      POSTGRES_PASSWORD: `p$HOME \${HOME} $$ 'q' "d" #h =e \\n \\`,
      ADMIN_PASSWORD: 'Aa1! #not-a-comment',
      DATA_ENCRYPTION_KEY: 'abc+/=def==',
      RESEND_API_KEY: "re_'single'",
      EMAIL_FROM: 'HR Team <hr@example.com>',
    };
    const dir = mkdtempSync(join(tmpdir(), 'render-env-'));
    try {
      writeFileSync(join(dir, '.env'), renderPayload(tricky).split('\n').slice(2).join('\n'));
      const names = ['DOMAIN', 'POSTGRES_PASSWORD', 'ADMIN_EMAIL', 'ADMIN_PASSWORD', 'DATA_ENCRYPTION_KEY', 'RESEND_API_KEY', 'EMAIL_FROM'];
      writeFileSync(
        join(dir, 'compose.yml'),
        `services:\n  t:\n    image: alpine\n    environment:\n${names.map((n) => `      ${n}: \${${n}}\n`).join('')}`,
      );
      const out = execFileSync('docker', ['compose', '--project-directory', dir, 'config', '--format', 'json'], {
        cwd: dir,
        encoding: 'utf8',
        // Only the .env file may supply the values.
        env: Object.fromEntries(Object.entries(process.env).filter(([k]) => !names.includes(k))),
      });
      // `config` prints a literal $ as $$ so its output can be fed back to Compose.
      const resolved = JSON.parse(out).services.t.environment;
      for (const n of names) assert.equal(resolved[n].replaceAll('$$', '$'), tricky[n], n);
    } finally {
      rmSync(dir, { recursive: true, force: true });
    }
  });
});

describe('render-env.mjs command', () => {
  const run = (env, args) => {
    try {
      const stdout = execFileSync(process.execPath, [SCRIPT, ...args], { env, encoding: 'utf8', stdio: 'pipe' });
      return { code: 0, stdout, stderr: '' };
    } catch (e) {
      return { code: e.status, stdout: e.stdout, stderr: e.stderr };
    }
  };

  it('AC-09.1 AC-09.2 writes the payload with mode 600 and prints no value', { skip: process.platform === 'win32' && 'POSIX file modes' }, () => {
    const dir = mkdtempSync(join(tmpdir(), 'render-env-'));
    try {
      const file = join(dir, 'payload');
      const env = { PATH: process.env.PATH, ...valid() };
      const r = run(env, [file]);
      assert.equal(r.code, 0);
      assert.equal(readFileSync(file, 'utf8'), renderPayload(env));
      assert.equal(statSync(file).mode & 0o777, 0o600);
      for (const v of Object.values(valid())) assert.ok(!r.stdout.includes(v));
    } finally {
      rmSync(dir, { recursive: true, force: true });
    }
  });

  it('AC-09.3 exits 1 with GitHub error annotations and writes nothing', () => {
    const dir = mkdtempSync(join(tmpdir(), 'render-env-'));
    try {
      const file = join(dir, 'payload');
      const { DATA_ENCRYPTION_KEY: _omitted, ...rest } = valid();
      const r = run({ PATH: process.env.PATH, ...rest }, [file]);
      assert.equal(r.code, 1);
      assert.match(r.stderr, /^::error::DATA_ENCRYPTION_KEY is missing or empty/m);
      assert.throws(() => statSync(file));
    } finally {
      rmSync(dir, { recursive: true, force: true });
    }
  });

  it('exits 2 without a payload path', () => {
    assert.equal(run({ PATH: process.env.PATH, ...valid() }, []).code, 2);
  });
});
