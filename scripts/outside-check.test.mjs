// Slice 50: scripts/outside-check.mjs, the check that runs on GitHub and not on the server.
import assert from 'node:assert/strict';
import { describe, it } from 'node:test';
import { main } from './outside-check.mjs';

const HOUR = 60 * 60 * 1000;
const NOW = Date.UTC(2026, 11, 29, 12);
const backup = (hoursAgo) =>
  `coresuite-${new Date(NOW - hoursAgo * HOUR).toISOString().replace(/[-:]|\.\d+/g, '')}.tar.age 10 ${'a'.repeat(64)}\n`;
const FULL = { DOMAIN: 'hr.example.com', VPS_HOST: 'h', VPS_USER: 'u', BACKUP_LIST_SSH_KEY: 'k', VPS_KNOWN_HOSTS: 'n' };

/** Runs the check; `answers` and `lists` are used one per try (the last one repeats), an Error is thrown. */
async function check({ answers = [200], lists = [backup(10)], env = FULL } = {}) {
  const lines = [];
  const calls = { site: [], list: 0, waits: [] };
  const next = (queue) => {
    const value = queue.length > 1 ? queue.shift() : queue[0];
    if (value instanceof Error) throw value;
    return value;
  };
  const code = await main({
    env,
    fetchFn: async (url, init) => {
      calls.site.push([url, init.redirect]);
      return { status: next(answers) };
    },
    list: async () => {
      calls.list += 1;
      return next(lists);
    },
    sleep: async (ms) => { calls.waits.push(ms); },
    now: NOW,
    out: { log: (m) => lines.push(m), error: (m) => lines.push(m) },
  });
  return { code, text: lines.join('\n'), calls };
}

describe('outside-check.mjs', () => {
  it('AC-50.7 AC-50.8 passes when the site answers and the newest backup is recent', async () => {
    const r = await check({ lists: [backup(100) + backup(35.9)] });
    assert.equal(r.code, 0, r.text);
    // The order of the list does not matter.
    assert.equal((await check({ lists: [backup(35.9) + backup(100)] })).code, 0);
    // A redirect to some other page must not count as an answer of the app.
    assert.deepEqual(r.calls.site, [['https://hr.example.com/api/health', 'manual']]);
    assert.deepEqual(r.calls.waits, []);
  });

  it('AC-50.7 a short interruption is not an outage: it tries three times, one minute apart', async () => {
    const r = await check({ answers: [502, new TypeError('fetch failed'), 200] });
    assert.equal(r.code, 0, r.text);
    assert.deepEqual(r.calls.waits, [60_000, 60_000]);
  });

  it('AC-61.10 reports a site whose database is down: its health page answers 503', async () => {
    const r = await check({ answers: [503] });
    assert.equal(r.code, 1);
    assert.match(r.text, /::error::The site is down: .*HTTP 503/);
  });

  it('AC-50.7 reports a site that is down, with the last answer', async () => {
    const r = await check({ answers: [502] });
    assert.equal(r.code, 1);
    assert.equal(r.calls.site.length, 3);
    assert.match(r.text, /::error::The site is down: .*HTTP 502/);
    assert.doesNotMatch(r.text, /::error::.*backup/i);
  });

  it('AC-50.11 names an error by its code only: the message can hold the address', async () => {
    const failure = Object.assign(new TypeError('fetch failed'), { cause: Object.assign(new Error('connect 203.0.113.7:443'), { code: 'ECONNREFUSED' }) });
    const r = await check({ answers: [failure], lists: [new Error('ssh: connect to host 203.0.113.7')] });
    assert.match(r.text, /ECONNREFUSED/);
    assert.doesNotMatch(r.text, /203\.0\.113|hr\.example\.com/);
  });

  it('AC-50.8 reports a backup that is 36 hours old, and a server without backups', async () => {
    const old = await check({ lists: [backup(36)] });
    assert.equal(old.code, 1);
    assert.match(old.text, /::error::.*newest backup is 36 hours old/);
    const none = await check({ lists: [''] });
    assert.equal(none.code, 1);
    assert.match(none.text, /::error::The server has no backups/);
  });

  it('AC-50.8 reports a server that cannot be asked, or that sends something else than a list, after three tries', async () => {
    for (const answer of [new Error('ssh exit 255'), 'Welcome\n']) {
      const r = await check({ lists: [answer] });
      assert.equal(r.code, 1);
      assert.equal(r.calls.list, 3);
      assert.match(r.text, /::error::The list of backups could not be read/);
    }
  });

  it('AC-50.8 reports both problems when both exist', async () => {
    const r = await check({ answers: [503], lists: [backup(50)] });
    assert.equal(r.code, 1);
    assert.equal((r.text.match(/::error::/g) ?? []).length, 2);
  });

  it('AC-50.8 a server that never sends its list does not hide that the site is down', async () => {
    const lines = [];
    // Never awaited: with this list the run does not end (the real one is stopped by the time limit of ssh).
    main({
      env: FULL,
      fetchFn: async () => ({ status: 502 }),
      list: () => new Promise(() => {}),
      sleep: async () => {},
      out: { log: (m) => lines.push(m), error: (m) => lines.push(m) },
    });
    await new Promise((resolve) => { setImmediate(resolve); });
    assert.match(lines.join('\n'), /::error::The site is down: .*HTTP 502/);
  });

  it('AC-50.9 names every missing setting and checks nothing', async () => {
    const r = await check({ env: { ...FULL, DOMAIN: '', VPS_KNOWN_HOSTS: undefined } });
    assert.equal(r.code, 1);
    assert.match(r.text, /DOMAIN is missing[\s\S]*VPS_KNOWN_HOSTS is missing/);
    assert.equal(r.calls.site.length + r.calls.list, 0);
  });
});
