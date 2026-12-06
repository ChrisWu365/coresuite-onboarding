// Slice 09: deploy/apply-env.sh, run with a fake `docker` on PATH that reports the existing containers' environment.
import { describe, it } from 'node:test';
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { chmodSync, copyFileSync, existsSync, mkdirSync, mkdtempSync, readFileSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { delimiter, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const SCRIPT = fileURLToPath(new URL('./apply-env.sh', import.meta.url));
const sha256 = (v) => createHash('sha256').update(v).digest('hex');

const KEY = 'current-key+/=';
const PG = 'current pg $ password';
const OLD_ENV = 'DOMAIN=old\n';
const BODY = 'DOMAIN="new"\nIMAGE_TAG="abc"\n';

// A command listed in fail.txt exits 1, as when the daemon is down.
// The fake answers `docker ps` with a container id per service listed in containers.txt and `docker inspect <id>`
// with that service's environment file. It records every call so tests can check the project filter.
const FAKE_DOCKER = `#!/usr/bin/env bash
dir="$(dirname "$0")"
echo "$*" >> "$dir/calls.log"
grep -qx "$1" "$dir/fail.txt" 2>/dev/null && { echo "docker: cannot connect" >&2; exit 1; }
case "$1" in
  ps)
    service="$(printf '%s\\n' "$@" | sed -n 's/^label=com.docker.compose.service=//p')"
    grep -qx "$service" "$dir/containers.txt" 2>/dev/null && echo "id-$service"
    ;;
  inspect)
    cat "$dir/env-\${@: -1}.txt"
    ;;
esac
exit 0
`;

/** Runs apply-env.sh in a fresh "coresuite" folder holding the old .env and the given containers. */
function apply({ containers = {}, keyHash = sha256(KEY), pgHash = sha256(PG), body = BODY, dockerFails = [], tmpIsDir = false } = {}) {
  const root = mkdtempSync(join(tmpdir(), 'apply-env-'));
  const app = join(root, 'coresuite');
  const bin = join(root, 'bin');
  mkdirSync(app);
  mkdirSync(bin);
  copyFileSync(SCRIPT, join(app, 'apply-env.sh'));
  writeFileSync(join(app, '.env'), OLD_ENV);
  writeFileSync(join(bin, 'docker'), FAKE_DOCKER);
  chmodSync(join(bin, 'docker'), 0o755);
  writeFileSync(join(bin, 'containers.txt'), Object.keys(containers).join('\n') + '\n');
  writeFileSync(join(bin, 'fail.txt'), dockerFails.map((c) => `${c}\n`).join(''));
  // A directory where the temp file goes makes the write itself fail.
  if (tmpIsDir) mkdirSync(join(app, '.env.tmp'));
  for (const [service, env] of Object.entries(containers)) {
    writeFileSync(join(bin, `env-id-${service}.txt`), Object.entries(env).map(([k, v]) => `${k}=${v}\n`).join('') + '\n');
  }
  const r = spawnSync('bash', [join(app, 'apply-env.sh')], {
    input: `${keyHash}\n${pgHash}\n${body}`,
    encoding: 'utf8',
    env: { ...process.env, PATH: `${bin}${delimiter}${process.env.PATH}` },
  });
  const result = {
    code: r.status,
    stdout: r.stdout,
    stderr: r.stderr,
    env: readFileSync(join(app, '.env'), 'utf8'),
    mode: statSync(join(app, '.env')).mode & 0o777,
    tmpLeft: existsSync(join(app, '.env.tmp')),
    calls: existsSync(join(bin, 'calls.log')) ? readFileSync(join(bin, 'calls.log'), 'utf8') : '',
  };
  rmSync(root, { recursive: true, force: true });
  return result;
}

const running = {
  api: { ASPNETCORE_ENVIRONMENT: 'Production', App__DataEncryptionKey: KEY, PATH: '/usr/bin' },
  postgres: { POSTGRES_USER: 'coresuite', POSTGRES_PASSWORD: PG },
};
const posix = process.platform !== 'win32';

describe('apply-env.sh', () => {
  it('AC-09.1 AC-09.6 replaces .env when the key and password match the running stack', () => {
    const r = apply({ containers: running });
    assert.equal(r.code, 0, r.stderr);
    assert.equal(r.env, BODY);
    if (posix) assert.equal(r.mode, 0o600);
    assert.equal(r.tmpLeft, false);
    assert.match(r.calls, /label=com\.docker\.compose\.project=coresuite/);
  });

  it('AC-09.7 refuses a different DATA_ENCRYPTION_KEY and leaves .env unchanged', () => {
    const r = apply({ containers: running, keyHash: sha256('another-key') });
    assert.equal(r.code, 1);
    assert.match(r.stderr, /DATA_ENCRYPTION_KEY in GitHub differs/);
    assert.ok(!r.stderr.includes(KEY));
    assert.equal(r.env, OLD_ENV);
    assert.equal(r.tmpLeft, false);
  });

  it('AC-09.10 refuses a different POSTGRES_PASSWORD and leaves .env unchanged', () => {
    const r = apply({ containers: running, pgHash: sha256('another password') });
    assert.equal(r.code, 1);
    assert.match(r.stderr, /POSTGRES_PASSWORD in GitHub differs/);
    assert.ok(!r.stderr.includes(PG));
    assert.equal(r.env, OLD_ENV);
    assert.equal(r.tmpLeft, false);
  });

  it('AC-09.7 refuses when the api container runs without a key', () => {
    const r = apply({ containers: { ...running, api: { ASPNETCORE_ENVIRONMENT: 'Production' } } });
    assert.equal(r.code, 1);
    assert.equal(r.env, OLD_ENV);
  });

  it('AC-09.7 AC-09.10 allows any values when no containers exist (first install)', () => {
    const r = apply({ containers: {}, keyHash: sha256('new-key'), pgHash: sha256('new-pg') });
    assert.equal(r.code, 0, r.stderr);
    assert.equal(r.env, BODY);
  });

  for (const command of ['ps', 'inspect']) {
    it(`AC-09.7 AC-09.10 fails closed when docker ${command} fails`, () => {
      const r = apply({ containers: running, keyHash: sha256('another-key'), dockerFails: [command] });
      assert.equal(r.code, 1);
      assert.match(r.stderr, /cannot query docker/);
      assert.equal(r.env, OLD_ENV);
      assert.equal(r.tmpLeft, false);
    });
  }

  it('AC-09.6 keeps the previous .env when writing the new one fails', () => {
    const r = apply({ containers: running, tmpIsDir: true });
    assert.notEqual(r.code, 0);
    assert.equal(r.env, OLD_ENV);
  });

  it('AC-09.6 rejects a malformed payload without touching .env', () => {
    for (const bad of [{ keyHash: 'not-a-hash' }, { body: '' }]) {
      const r = apply({ containers: running, ...bad });
      assert.equal(r.code, 1, JSON.stringify(bad));
      assert.equal(r.env, OLD_ENV);
      assert.equal(r.tmpLeft, false);
    }
  });
});
