// Slice 36: deploy/backup-serve.sh, the only command the operator's backup key can run on the server.
import { afterEach, beforeEach, describe, it } from 'node:test';
import assert from 'node:assert/strict';
import { sandbox } from './test-support.mjs';

const NAME = 'coresuite-20261216T133000Z.tar.age';
const SUM = 'a'.repeat(64);
let box;
const ask = (request) => box.run('./backup-serve.sh', [], { SSH_ORIGINAL_COMMAND: request });

beforeEach(() => {
  box = sandbox();
  box.write(`coresuite-backup/${NAME}`, 'encrypted bytes');
  box.write(`coresuite-backup/${NAME}.sha256`, `${SUM}\n`);
  box.write('coresuite-backup/coresuite-20261217T133000Z.tar.age', 'no checksum yet');
  box.write('coresuite-backup/recipient.txt', 'age1recipient');
});
afterEach(() => box.remove('.'));

describe('backup-serve.sh', () => {
  it('AC-36.4 lists complete backups with size and checksum', () => {
    const r = ask('list');
    assert.equal(r.code, 0, r.output);
    assert.equal(r.stdout, `${NAME} 15 ${SUM}\n`);
  });

  it('AC-36.4 sends one backup, and AC-36.18 notes that it was fetched', () => {
    assert.equal(ask(`get ${NAME}`).stdout, 'encrypted bytes');
    assert.ok(!box.exists('coresuite-backup/last-fetched'));
    assert.equal(ask(`fetched ${NAME}`).code, 0);
    assert.ok(box.exists('coresuite-backup/last-fetched'));
  });

  it('AC-36.4 refuses everything else', () => {
    const refused = [
      '',
      'bash',
      'get recipient.txt',
      'get ../coresuite/.env',
      `get ../coresuite-backup/${NAME}`,
      'get coresuite-20200101T000000Z.tar.age',
      `get ${NAME} recipient.txt`,
      `get ${NAME}; cat recipient.txt`,
      `get ${NAME}\ncat recipient.txt`,
      `fetched ${NAME}$(touch pwned)`,
      'list; touch pwned',
    ];
    for (const request of refused) {
      const r = ask(request);
      assert.equal(r.code, 2, request);
      assert.equal(r.stdout, '', request);
    }
    assert.ok(!box.exists('coresuite-backup/pwned'));
  });
});
