// Slice 09: validation and quoting of the production .env (scripts/render-env.mjs).
import { describe, it } from 'node:test';
import assert from 'node:assert/strict';
import { execFileSync, spawnSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { main, quoteEnvValue, renderPayload, REQUIRED, validateSecrets } from './render-env.mjs';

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

const sha256 = (v) => createHash('sha256').update(v).digest('hex');

describe('validateSecrets', () => {
  it('AC-09.1 AC-18.16 accepts the required secrets without email settings', () => {
    assert.deepEqual(validateSecrets(valid()), []);
  });

  for (const name of ['DOMAIN', 'POSTGRES_PASSWORD', 'POSTGRES_APP_PASSWORD', 'ADMIN_EMAIL', 'ADMIN_PASSWORD', 'DATA_ENCRYPTION_KEY', 'GRAFANA_ADMIN_PASSWORD']) {
    it(`AC-09.3 AC-18.16 AC-30.12 names ${name} when it is missing or empty, never a value`, () => {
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
    for (const name of ['ADMIN_PASSWORD', 'RESEND_API_KEY', 'DOMAIN', 'GRAFANA_ADMIN_PASSWORD']) {
      for (const br of ['\n', '\r']) {
        const env = { ...valid(), EMAIL_FROM: 'a@b.c', [name]: `x${br}EVIL=1` };
        assert.ok(validateSecrets(env).includes(`${name} must not contain a line break.`), `${name} ${JSON.stringify(br)}`);
      }
    }
  });

  const DOMAIN_ERROR =
    'DOMAIN must be the public host name only, for example hr.example.com: no scheme, port, path or spaces, not localhost or a reserved name such as .local.';

  it('AC-09.11 accepts a public host name as DOMAIN', () => {
    for (const domain of ['coresuite-hr.eastus.cloudapp.azure.com', 'HR.Example.COM', 'a.io', 'xn--bcher-kva.com', 'shop.xn--p1ai', 'hr.example.com', 'test.example.org']) {
      assert.deepEqual(validateSecrets({ ...valid(), DOMAIN: domain }), [], domain);
    }
  });

  it('AC-09.11 rejects localhost, a reserved suffix, a URL, a port, a path, spaces or an IP address as DOMAIN, never echoing it', () => {
    const bad = [
      'localhost', 'LOCALHOST', 'intranet', 'https://hr.example.com', 'hr.example.com/', 'hr.example.com:443',
      'hr.example.com/app', ' hr.example.com', 'hr.example.com ', 'hr example.com', '203.0.113.10', 'hr..example.com',
      '-hr.example.com', 'hr-.example.com', '.hr.example.com', 'hr.example.com.', `${'a'.repeat(64)}.example.com`,
      'app.localhost', 'hr.local', 'hr.internal', 'hr.test', 'hr.invalid', 'hr.example', 'HR.LOCAL',
    ];
    for (const domain of bad) {
      assert.deepEqual(validateSecrets({ ...valid(), DOMAIN: domain }), [DOMAIN_ERROR], JSON.stringify(domain));
    }
  });

  it("AC-09.5 rejects ';' in POSTGRES_PASSWORD", () => {
    assert.deepEqual(validateSecrets({ ...valid(), POSTGRES_PASSWORD: 'a;b' }), ["POSTGRES_PASSWORD must not contain ';'."]);
  });

  it("AC-30.17 rejects ';' in POSTGRES_APP_PASSWORD, never echoing it", () => {
    assert.deepEqual(validateSecrets({ ...valid(), POSTGRES_APP_PASSWORD: 'a;b' }), ["POSTGRES_APP_PASSWORD must not contain ';'."]);
  });

  it('AC-30.17 rejects one password for both database roles, never echoing it', () => {
    assert.deepEqual(validateSecrets({ ...valid(), POSTGRES_APP_PASSWORD: valid().POSTGRES_PASSWORD }), [
      'POSTGRES_APP_PASSWORD must differ from POSTGRES_PASSWORD.',
    ]);
  });
});

describe('renderPayload', () => {
  it('AC-09.1 starts with the key and password hashes, then every value, image coordinates last', () => {
    const env = { ...valid(), RESEND_API_KEY: 're_1', EMAIL_FROM: 'hr@example.com' };
    const lines = renderPayload(env).split('\n');
    assert.equal(lines[0], sha256(env.DATA_ENCRYPTION_KEY));
    assert.equal(lines[1], sha256(env.POSTGRES_PASSWORD));
    assert.deepEqual(lines.slice(2).map((l) => l.split('=')[0]), [
      'DOMAIN', 'POSTGRES_PASSWORD', 'POSTGRES_APP_PASSWORD', 'ADMIN_EMAIL', 'ADMIN_PASSWORD', 'DATA_ENCRYPTION_KEY', 'GRAFANA_ADMIN_PASSWORD',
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
  const run = (env) => {
    const r = spawnSync(process.execPath, [SCRIPT], { env: { PATH: process.env.PATH, ...env }, encoding: 'utf8' });
    return { code: r.status, stdout: r.stdout, stderr: r.stderr };
  };

  it('AC-09.1 AC-09.2 prints the payload to stdout only, and no value on stderr', () => {
    const r = run(valid());
    assert.equal(r.code, 0, r.stderr);
    assert.equal(r.stdout, renderPayload(valid()));
    for (const v of Object.values(valid())) assert.ok(!r.stderr.includes(v));
  });

  it('AC-09.3 exits 1 with GitHub error annotations and prints no payload', () => {
    const { DATA_ENCRYPTION_KEY: _omitted, ...rest } = valid();
    const r = run(rest);
    assert.equal(r.code, 1);
    assert.match(r.stderr, /^::error::DATA_ENCRYPTION_KEY is missing or empty/m);
    assert.equal(r.stdout, '');
  });

  it('AC-09.2 refuses to print the secrets to a terminal', () => {
    let written = '';
    const code = main({ isTTY: true, write: (chunk) => { written += chunk; } });
    assert.equal(code, 2);
    assert.equal(written, '');
  });
});

describe('documentation of the secrets', () => {
  const read = (path) => readFileSync(new URL(`../${path}`, import.meta.url), 'utf8');

  it('AC-18.16 .env.example, deploy/README.md and the deploy job name every required secret', () => {
    const example = read('.env.example');
    const readme = read('deploy/README.md');
    const workflow = read('.github/workflows/deploy-app.yml');
    for (const name of REQUIRED) {
      assert.match(example, new RegExp(`^${name}=`, 'm'), `.env.example lacks ${name}`);
      assert.ok(readme.includes(`\`${name}\``), `deploy/README.md lacks ${name}`);
      // DOMAIN may come from the caller (a test server's host name) before the secret.
      assert.match(workflow, new RegExp(`${name}: \\$\\{\\{ ${name === 'DOMAIN' ? '(inputs\\.domain \\|\\| )?' : ''}secrets\\.${name} \\}\\}`), `the render step lacks ${name}`);
    }
  });
});

describe('the environment named in messages (Slice 44)', () => {
  it('AC-44.14 names production by default', () => {
    const errors = validateSecrets({ ...valid(), DOMAIN: '' });
    assert.ok(errors.some((e) => e.includes("GitHub 'production' environment")));
  });

  it('AC-44.14 names the environment the deploy runs in', () => {
    const errors = validateSecrets({ ...valid(), DOMAIN: '', DEPLOY_ENVIRONMENT: 'test' });
    assert.ok(errors.some((e) => e.includes("GitHub 'test' environment") && e.startsWith('DOMAIN')));
    assert.ok(!errors.some((e) => e.includes('production')));
  });

  it('AC-44.14 the success message names the environment too', () => {
    const lines = [];
    const out = { isTTY: false, write() {} };
    const saved = [process.env, console.error];
    process.env = { ...valid(), DEPLOY_ENVIRONMENT: 'test' };
    console.error = (m) => lines.push(m);
    try {
      assert.equal(main(out), 0);
    } finally {
      [process.env, console.error] = saved;
    }
    assert.deepEqual(lines, ['Rendered the test .env payload.']);
  });
});
