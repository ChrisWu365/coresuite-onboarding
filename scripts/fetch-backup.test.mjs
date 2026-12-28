// Slice 36: scripts/fetch-backup.mjs on the operator's computer, against a fake server.
import { afterEach, beforeEach, describe, it } from 'node:test';
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { mkdtempSync, readdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { Readable } from 'node:stream';
import { pipeline } from 'node:stream/promises';
import { fileURLToPath } from 'node:url';
import { backupTime, fetchBackups, parseList, showMessage, sshServer, toKeep } from './fetch-backup.mjs';

const DAY = 24 * 60 * 60 * 1000;
const NOW = Date.UTC(2026, 11, 16, 20);
const nameAt = (time) => `coresuite-${new Date(time).toISOString().replace(/[-:]|\.\d+/g, '')}.tar.age`;
const daysAgo = (days) => nameAt(NOW - days * DAY);
const sum = (text) => createHash('sha256').update(text).digest('hex');

let dir;
beforeEach(() => { dir = mkdtempSync(join(tmpdir(), 'fetch-backup-')); });
afterEach(() => rmSync(dir, { recursive: true, force: true }));

/** A server holding `files` (name to content); `sent` replaces what actually arrives. */
function fakeServer(files, sent = {}) {
  const requests = [];
  return {
    requests,
    list: async () => Object.entries(files).map(([name, text]) => `${name} ${text.length} ${sum(text)}\n`).join(''),
    get: async (name, ...streams) => {
      requests.push(`get ${name}`);
      await pipeline(Readable.from([Buffer.from(sent[name] ?? files[name])]), ...streams);
    },
    fetched: async (name) => { requests.push(`fetched ${name}`); },
  };
}
const run = (server, now = NOW) => fetchBackups({ server, dir, now, log: () => {} });
const backups = () => readdirSync(dir).filter((name) => backupTime(name) !== null).sort();

describe('fetch-backup.mjs', () => {
  it('AC-36.4 fetches only what is new, checks it and confirms it to the server', async () => {
    const server = fakeServer({ [daysAgo(1)]: 'yesterday', [daysAgo(0.5)]: 'today' });
    writeFileSync(join(dir, daysAgo(1)), 'already here');
    await run(server);
    assert.equal(readFileSync(join(dir, daysAgo(0.5)), 'utf8'), 'today');
    assert.equal(readFileSync(join(dir, `${daysAgo(0.5)}.sha256`), 'utf8'), `${sum('today')}\n`);
    assert.deepEqual(server.requests, [`get ${daysAgo(0.5)}`, `fetched ${daysAgo(0.5)}`]);
  });

  it('AC-36.4 discards a damaged or cut-off download and does not confirm it', async () => {
    for (const arrived of ['tod', 'TODAY']) {
      const server = fakeServer({ [daysAgo(0.5)]: 'today' }, { [daysAgo(0.5)]: arrived });
      await assert.rejects(run(server), /arrived damaged/);
      assert.deepEqual(readdirSync(dir), []);
      assert.deepEqual(server.requests, [`get ${daysAgo(0.5)}`]);
    }
  });

  it('AC-36.5 keeps 14 days and one backup per month for 6 months', async () => {
    const old = Array.from({ length: 300 }, (_, i) => daysAgo(i + 1));
    for (const name of old) writeFileSync(join(dir, name), 'x');
    writeFileSync(join(dir, 'notes.txt'), 'mine');
    await run(fakeServer({ [daysAgo(0.5)]: 'today' }));
    const months = ['20261130', '20261031', '20260930', '20260831', '20260731'].map((day) => `coresuite-${day}T200000Z.tar.age`);
    assert.deepEqual(backups(), [...months, ...old.slice(0, 14), daysAgo(0.5)].sort());
    assert.ok(readdirSync(dir).includes('notes.txt'));
  });

  it('AC-36.5 never removes the newest backup, however old it is', () => {
    const names = [daysAgo(400), daysAgo(401)];
    assert.deepEqual([...toKeep(names, NOW)], [daysAgo(400)]);
  });

  it('AC-36.18 complains when the newest backup on the server is 36 hours old or there is none', async () => {
    await run(fakeServer({ [daysAgo(1.49)]: 'fresh enough' }));
    await assert.rejects(run(fakeServer({ [daysAgo(1.5)]: 'stale' })), /newest backup is 36 hours old/);
    await assert.rejects(run(fakeServer({})), /no backups/);
  });

  it('AC-36.4 refuses a list with anything but backups in it', () => {
    for (const line of ['../evil 1 ' + 'a'.repeat(64), `${daysAgo(1)} x ${'a'.repeat(64)}`, `${daysAgo(1)} 1 short`, 'Welcome']) {
      assert.throws(() => parseList(`${line}\n`), /unexpected list/);
    }
  });

  it('AC-36.18 reports a server that cannot be reached', async () => {
    // Node stands in for ssh: it does not know ssh's options and exits with an error.
    await assert.rejects(sshServer(process.execPath).list(), /The server could not be read/);
    await assert.rejects(sshServer('no-such-program').list(), /ENOENT/);
  });

  it('AC-36.4 asks the configured host only, and never waits for an answer', { skip: process.platform === 'win32' && 'needs /bin/echo' }, async () => {
    const asked = await sshServer('/bin/echo').list();
    assert.match(asked, /BatchMode=yes .*StrictHostKeyChecking=yes .*coresuite-backup list\n$/);
  });

  it('AC-50.8 stops an ssh that hangs, when it has a time limit', { skip: process.platform === 'win32' && 'needs a shell script' }, async () => {
    const hanging = join(dir, 'ssh');
    writeFileSync(hanging, '#!/bin/sh\nexec sleep 30\n', { mode: 0o755 });
    const started = Date.now();
    await assert.rejects(sshServer(hanging, { timeout: 200 }).list(), /The server could not be read/);
    assert.ok(Date.now() - started < 10_000);
  });

  it('AC-36.18 shows the message in a window on Windows, as data and not as code', { skip: process.platform !== 'win32' && 'Windows only' }, () => {
    let call;
    showMessage("it's $(bad)", (...args) => { call = args; });
    assert.equal(call[0], 'C:\\Windows\\System32\\WindowsPowerShell\\v1.0\\powershell.exe');
    assert.ok(!call[1].join(' ').includes('bad'));
    assert.equal(call[2].env.BACKUP_MESSAGE, "it's $(bad)");
  });

  it('refuses to fill a repository with backups', { skip: process.platform === 'win32' && 'would open a window' }, () => {
    const r = spawnSync(process.execPath, [fileURLToPath(new URL('./fetch-backup.mjs', import.meta.url))], { cwd: fileURLToPath(new URL('.', import.meta.url)), encoding: 'utf8' });
    assert.equal(r.status, 1);
    assert.match(r.stderr, /not in the repository/);
  });
});
