// Slice 44: the check that stops a test-server run before Azure is touched when a value is missing (scripts/check-env.mjs).
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { describe, it } from 'node:test';
import { fileURLToPath } from 'node:url';
import { missingNames } from './check-env.mjs';

const SCRIPT = fileURLToPath(new URL('./check-env.mjs', import.meta.url));

describe('missingNames', () => {
  it('AC-44.9 lists every name that is unset or empty, in the order asked', () => {
    assert.deepEqual(missingNames({ A: 'x', B: '', D: '   ' }, ['A', 'B', 'C', 'D']), ['B', 'C', 'D']);
  });

  it('AC-44.9 returns nothing when every value is there', () => {
    assert.deepEqual(missingNames({ A: 'x', B: 'y' }, ['A', 'B']), []);
  });
});

describe('check-env.mjs', () => {
  const run = (env, names) =>
    spawnSync(process.execPath, [SCRIPT, ...names], { env: { PATH: process.env.PATH, ...env }, encoding: 'utf8' });

  it('AC-44.9 AC-44.10 fails naming every missing value and never prints a value', () => {
    const r = run({ AZURE_CLIENT_ID: 'super-secret-value', VPS_USER: '' }, ['AZURE_CLIENT_ID', 'VPS_USER', 'AZURE_TENANT_ID']);
    assert.equal(r.status, 1);
    assert.match(r.stderr, /VPS_USER/);
    assert.match(r.stderr, /AZURE_TENANT_ID/);
    assert.match(r.stderr, /'test' environment/);
    assert.doesNotMatch(r.stderr + r.stdout, /AZURE_CLIENT_ID|super-secret-value/);
  });

  it('AC-44.9 succeeds quietly when every value is there', () => {
    const r = run({ A: 'one', B: 'two' }, ['A', 'B']);
    assert.equal(r.status, 0);
    assert.doesNotMatch(r.stderr + r.stdout, /one|two/);
  });

  it('AC-44.9 refuses to run without names', () => {
    assert.equal(run({}, []).status, 2);
  });
});
