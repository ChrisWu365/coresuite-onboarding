// Slice 36: deploy/backup.sh with fake docker, age and curl (fakes.test.mjs). The real cycle runs in CI's e2e job.
import { afterEach, beforeEach, describe, it } from 'node:test';
import assert from 'node:assert/strict';
import { spawn } from 'node:child_process';
import { once } from 'node:events';
import { readdirSync, readFileSync, utimesSync } from 'node:fs';
import { join } from 'node:path';
import { bashPath, sandbox, sha256 } from './fakes.test.mjs';

const KEY = 'data-key+/=';
const SECRETS = { key: KEY, resend: 're_secret', from: 'HR <hr@example.com>', admin: 'admin@example.com' };
const API_ENV = `PATH=/usr/bin
App__DataEncryptionKey=${KEY}
App__Version=abc123
ADMIN_EMAIL=${SECRETS.admin}
Resend__ApiKey=${SECRETS.resend}
Resend__From=${SECRETS.from}
`;
// What pg_restore prints for a saved database: two documents, one quoted table name, one empty table.
const DUMP_SQL = [
  '-- PostgreSQL database dump',
  'COPY hr.documents (id, file_name, storage_key) FROM stdin;',
  '1\tpassport.pdf\t2026/12/aaa',
  '2\tvisa.pdf\t2026/12/bbb',
  '\\.',
  'COPY identity."AspNetUsers" ("Id", "Email") FROM stdin;',
  '1\tadmin@example.com',
  '\\.',
  'COPY hr.sites (id) FROM stdin;',
  '\\.',
  '',
].join('\n');
const BACKUP = /^coresuite-\d{8}T\d{6}Z\.tar\.age$/;

let box;
const backup = (args = [], env = {}) => box.run('./backup.sh', args, { COMPOSE_DIR: '/srv/coresuite', ...env });
const complete = () => readdirSync(box.backups).filter((name) => BACKUP.test(name)).sort();
const leftovers = () => readdirSync(box.backups).filter((name) => /^\.(work|partial)/.test(name));

beforeEach(() => {
  box = sandbox();
  box.write('coresuite-backup/recipient.txt', 'age1recipient\n');
  box.write('bin/containers.txt', 'postgres\napi\n');
  box.write('bin/api.env', API_ENV);
  box.write('bin/db.dump', 'binary dump');
  box.write('bin/dump.sql', DUMP_SQL);
  box.write('bin/volumes/coresuite_pgdata/PG_VERSION', '16');
  box.write('bin/volumes/coresuite_storage/2026/12/aaa', 'file a');
  box.write('bin/volumes/coresuite_storage/2026/12/bbb', 'file b');
  box.write('bin/volumes/coresuite_keys/signing.xml', 'signing key');
});
afterEach(() => box.remove('.'));

/** Fails the run at one step while an older backup exists, and checks what AC-36.3 promises. */
function assertFailedCleanly(r, reason) {
  assert.equal(r.code, 1, r.output);
  assert.match(r.stderr, reason);
  assert.deepEqual(complete(), ['coresuite-20200101T000000Z.tar.age']);
  assert.equal(box.read('coresuite-backup/coresuite-20200101T000000Z.tar.age'), 'older');
  assert.deepEqual(leftovers(), []);
  assert.match(box.read('coresuite-backup/last-result'), /^failed \S+ while /);
}

// The wiring around the script. CI's e2e job installs and runs the real service.
describe('backup wiring', () => {
  const text = (path) => readFileSync(new URL(path, import.meta.url), 'utf8');

  it('AC-36.1 the timer runs every night in New Zealand time, also after the server was off', () => {
    const bootstrap = text('./bootstrap-vps.sh');
    assert.match(bootstrap, /^OnCalendar=\*-\*-\* 02:30:00 Pacific\/Auckland$/m);
    assert.match(bootstrap, /^Persistent=true$/m);
    assert.match(bootstrap, /^systemctl enable --now coresuite-backup\.timer$/m);
  });

  it('AC-30.15 the dump runs as the owner, whom row-level security does not filter, and would fail rather than skip rows', () => {
    // pg_dump switches row security off and stops with an error if it would apply; --enable-row-security gives that up.
    assert.match(text('./backup.sh'), /pg_dump -U coresuite -d coresuite /);
    assert.doesNotMatch(text('./backup.sh'), /enable-row-security/);
  });

  it('AC-36.7 a deploy backs up before it changes the settings or starts the new version, and stops when that fails', () => {
    const deploy = text('../.github/workflows/deploy-app.yml');
    const order = ['VPS is not provisioned', 'backup.sh --deploy', 'nothing was deployed', 'exit 1', 'bash ~/coresuite/apply-env.sh', 'docker compose up -d'];
    let at = 0;
    for (const step of order) {
      at = deploy.indexOf(step, at);
      assert.notEqual(at, -1, `${step} is missing or out of order`);
    }
  });
});

describe('backup.sh', () => {
  it('AC-36.1 AC-36.4 saves the database, the files, the keys, the date and the version in one encrypted file', () => {
    const r = backup();
    assert.equal(r.code, 0, r.output);
    const [name] = complete();
    const file = box.read(`coresuite-backup/${name}`);
    assert.ok(file.startsWith('encrypted\n'));
    for (const part of ['document-keys', 'db.dump', 'storage.tar', 'keys.tar', 'binary dump', 'file a', 'file b', 'signing key']) {
      assert.ok(file.includes(part), `${part} is missing`);
    }
    assert.ok(file.includes(`format 1\ncreated ${name.slice(10, 26)}\nversion abc123\ndata-key-sha256 ${sha256(KEY)}\n`));
    assert.ok(file.includes('table hr.documents 2\ntable identity."AspNetUsers" 1\ntable hr.sites 0\n'));
    assert.equal(box.read('coresuite-backup/last-result'), `ok ${name.slice(10, 26)}\n`);
    assert.match(box.read(`coresuite-backup/${name}.sha256`), /^[0-9a-f]{64}\n$/);
    assert.deepEqual(leftovers(), []);
  });

  it('AC-36.2 copies the files after the database, stops no container and only reads the volumes', () => {
    assert.equal(backup().code, 0);
    const calls = box.read('bin/calls.log');
    assert.ok(calls.indexOf('pg_dump') < calls.indexOf('coresuite_storage:/data:ro --entrypoint tar'));
    assert.doesNotMatch(calls, /docker (stop|restart|kill|compose)/);
    assert.doesNotMatch(calls, /coresuite_(storage|keys):\/data /);
  });

  it('AC-60.20 saves the list of deleted companies, read after the database so that a deletion in between is on it', () => {
    box.write('bin/volumes/coresuite_deletions/deleted-companies.jsonl', '{"tenantId":"gone"}\n');
    assert.equal(backup().code, 0);
    const file = box.read(`coresuite-backup/${complete()[0]}`);
    assert.ok(file.includes('deleted-companies.jsonl') && file.includes('{"tenantId":"gone"}'));
    const calls = box.read('bin/calls.log');
    assert.ok(calls.indexOf('pg_dump') < calls.indexOf('coresuite_deletions:/data:ro'));
  });

  it('AC-60.20 saves an empty list when no version with the volume has run yet, and does not create the volume', () => {
    assert.equal(backup().code, 0);
    assert.ok(box.read(`coresuite-backup/${complete()[0]}`).includes('deleted-companies.jsonl'));
    assert.doesNotMatch(box.read('bin/calls.log'), /coresuite_deletions:/);
  });

  it('AC-36.2 starts again when a document was replaced during the copy, and succeeds when all files are there', () => {
    box.remove('bin/volumes/coresuite_storage/2026/12/bbb');
    box.write('bin/late/coresuite_storage/2026/12/bbb', 'file b');
    const r = backup();
    assert.equal(r.code, 0, r.output);
    assert.equal(box.read('bin/calls.log').match(/pg_dump/g).length, 2);
    assert.ok(box.read(`coresuite-backup/${complete()[0]}`).includes('file b'));
  });

  it('AC-36.2 AC-36.3 fails after three tries when a recorded document has no file', () => {
    box.write('coresuite-backup/coresuite-20200101T000000Z.tar.age', 'older');
    box.remove('bin/volumes/coresuite_storage/2026/12/bbb');
    const r = backup();
    assertFailedCleanly(r, /1 document file\(s\) are missing from the copy \(try 3 of 3\)/);
    assert.equal(box.read('bin/calls.log').match(/pg_dump/g).length, 3);
  });

  for (const [step, reason] of [
    ['pg_dump', /FAILED while saving the database/],
    ['tar-coresuite_storage', /documents without a file after 3 tries/],
    ['tar-coresuite_keys', /FAILED while saving the sign-in keys/],
    ['age', /FAILED while encrypting the backup/],
  ]) {
    it(`AC-36.3 AC-36.14 removes the partial result and sends an email when ${step} fails`, () => {
      box.write('coresuite-backup/coresuite-20200101T000000Z.tar.age', 'older');
      box.write('bin/fail.txt', `${step}\n`);
      assertFailedCleanly(backup(), reason);
      const mail = box.read('bin/mail.txt');
      assert.match(mail, /CoreSuite backup failed/);
      assert.ok(mail.includes('"to":["admin@example.com"]'));
    });
  }

  it('AC-36.14 is marked failed when email is switched off, and when sending fails', () => {
    box.write('coresuite-backup/coresuite-20200101T000000Z.tar.age', 'older');
    box.write('bin/fail.txt', 'pg_dump\ncurl\n');
    assertFailedCleanly(backup(), /the message could not be sent/);
    box.write('bin/api.env', `App__DataEncryptionKey=${KEY}\n`);
    assertFailedCleanly(backup(), /email is switched off/);
  });

  it('AC-36.15 no secret and no address is on a command line, in the output or in a file name', () => {
    box.write('bin/fail.txt', 'age\n');
    const failed = backup();
    box.write('bin/fail.txt', '');
    const worked = backup();
    assert.deepEqual([failed.code, worked.code], [1, 0], worked.output);
    const visible = [failed.output, worked.output, box.read('bin/calls.log'), ...readdirSync(box.backups)].join('\n');
    for (const secret of Object.values(SECRETS)) assert.ok(!visible.includes(secret), `${secret} is visible`);
    assert.ok(!visible.includes('passport.pdf'));
  });

  it('the key only ever goes to Resend, whatever the environment says', () => {
    box.write('bin/fail.txt', 'pg_dump\n');
    assert.equal(backup([], { RESEND_URL: 'https://elsewhere.example/emails' }).code, 1);
    const sent = box.read('bin/calls.log').split('\n').filter((line) => line.startsWith('curl '));
    assert.equal(sent.length, 1);
    assert.match(sent[0], / https:\/\/api\.resend\.com\/emails$/);
    assert.doesNotMatch(sent[0], /elsewhere/);
  });

  it('AC-36.5 keeps the newest 7 and removes nothing else', () => {
    for (let day = 1; day <= 9; day++) {
      box.write(`coresuite-backup/coresuite-2020010${day}T000000Z.tar.age`, 'older');
      box.write(`coresuite-backup/coresuite-2020010${day}T000000Z.tar.age.sha256`, 'sum');
    }
    box.write('coresuite-backup/notes.txt', 'mine');
    assert.equal(backup().code, 0);
    assert.equal(complete().length, 7);
    assert.equal(complete()[0], 'coresuite-20200104T000000Z.tar.age');
    assert.ok(!box.exists('coresuite-backup/coresuite-20200103T000000Z.tar.age.sha256'));
    assert.ok(box.exists('coresuite-backup/notes.txt'));
  });

  it('AC-36.5 keeps every backup of the last 7 days, however many deploys there were', () => {
    const at = (hours) => `coresuite-${new Date(Date.now() - hours * 3_600_000).toISOString().replace(/[-:]|\.\d+/g, '')}.tar.age`;
    const recent = Array.from({ length: 10 }, (_, i) => at(i * 16 + 1));
    for (const name of [...recent, at(8 * 24)]) box.write(`coresuite-backup/${name}`, 'older');
    assert.equal(backup().code, 0);
    assert.equal(complete().length, 11);
    for (const name of recent) assert.ok(complete().includes(name), name);
  });

  it('AC-36.6 stops with a clear message while another backup runs', { skip: process.platform === 'win32' && 'needs flock' }, async () => {
    const lock = bashPath(join(box.backups, '.lock'));
    const other = spawn('flock', [lock, '-c', 'echo locked; exec sleep 30'], { stdio: ['ignore', 'pipe', 'ignore'] });
    try {
      await once(other.stdout, 'data');
      const r = backup([], { LOCK_WAIT: '0' });
      assert.equal(r.code, 1);
      assert.match(r.stderr, /another backup is still running/);
      assert.doesNotMatch(box.read('bin/calls.log'), /pg_dump/);
    } finally {
      other.kill();
    }
  });

  it('AC-36.8 a deploy to a new server skips the backup and says so', () => {
    box.write('bin/containers.txt', '');
    box.remove('bin/volumes');
    box.write('bin/volumes/other_pgdata/x', '');
    const r = backup(['--deploy']);
    assert.equal(r.code, 0, r.output);
    assert.match(r.stdout, /nothing to back up/);
    assert.deepEqual(complete(), []);
  });

  it('AC-36.7 a deploy fails when the stack is stopped but its data exists, and when docker does not answer', () => {
    box.write('bin/containers.txt', '');
    const stopped = backup(['--deploy']);
    assert.equal(stopped.code, 1);
    assert.match(stopped.stderr, /the database is not running/);
    box.write('bin/fail.txt', 'ps\n');
    assert.match(backup(['--deploy']).stderr, /cannot query docker/);
  });

  it('AC-36.7 names the set-up step when the server has no backup key', () => {
    box.remove('coresuite-backup/recipient.txt');
    const r = backup(['--deploy']);
    assert.equal(r.code, 1);
    assert.match(r.stderr, /bootstrap-vps\.sh/);
  });

  it('AC-36.18 sends an email when nothing has been fetched for 7 days, and the backup still succeeds', () => {
    const age = (days) => {
      const time = Date.now() / 1000 - days * 86_400;
      utimesSync(join(box.backups, 'last-fetched'), time, time);
    };
    box.write('coresuite-backup/last-fetched', '');
    age(6.5);
    assert.equal(backup().code, 0);
    assert.ok(!box.exists('bin/mail.txt'));
    age(7.1);
    assert.equal(backup().code, 0);
    assert.match(box.read('bin/mail.txt'), /none has been copied to your computer for 7 days/);
  });
});
