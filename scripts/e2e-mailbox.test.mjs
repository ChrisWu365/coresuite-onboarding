import assert from 'node:assert/strict';
import { after, before, test } from 'node:test';
import { createMailbox, TEST_KEY } from './e2e-mailbox.mjs';

const lines = [];
let server;
let base;

before(async () => {
  server = createMailbox();
  await new Promise((resolve) => server.listen(0, '127.0.0.1', resolve));
  base = `http://127.0.0.1:${server.address().port}`;
  for (const name of ['log', 'info', 'warn', 'error']) console[name] = (...parts) => lines.push(parts.join(' '));
});
after(() => new Promise((resolve) => server.close(resolve)));

const UUID = /^[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}$/;
const mail = (to, extra = {}) => ({ from: 'Acme <no-reply@example.com>', to: [to], subject: 'Hello', text: 'https://localhost/x?token=secret', ...extra });
const post = (path, body, headers = {}) =>
  fetch(base + path, { method: 'POST', headers: { Authorization: `Bearer ${TEST_KEY}`, ...headers }, body: typeof body === 'string' ? body : JSON.stringify(body) });
const messages = async (to) => (await fetch(`${base}/messages?to=${encodeURIComponent(to)}`)).json();

test('AC-64.1 one email is answered with an id and kept with its sender, reply-to, text and attachments', async () => {
  const response = await post('/emails', mail('One@Example.com', {
    reply_to: ['office@example.com'],
    attachments: [{ filename: 'contract.pdf', content: Buffer.from('12345').toString('base64'), content_type: 'application/pdf' }],
  }));
  assert.equal(response.status, 200);
  assert.match((await response.json()).id, UUID);
  // A plan with a daily limit answers with this header; the mailbox acts as one without (EmailQuota.cs).
  assert.equal(response.headers.get('x-resend-daily-quota'), null);
  const [kept, ...others] = await messages('one@example.com');
  assert.deepEqual(others, []);
  assert.deepEqual(kept, {
    id: kept.id,
    to: ['One@Example.com'],
    from: 'Acme <no-reply@example.com>',
    replyTo: ['office@example.com'],
    subject: 'Hello',
    text: 'https://localhost/x?token=secret',
    attachments: [{ filename: 'contract.pdf', size: 5 }],
  });
});

test('AC-64.3 a test reads only the emails of its own address, oldest first, whatever the letter case', async () => {
  await post('/emails', mail('two@example.com', { subject: 'First' }));
  await post('/emails', mail('two@example.com.au', { subject: 'Somebody else' }));
  await post('/emails', mail('two@example.com', { subject: 'Second' }));
  assert.deepEqual((await messages('TWO@example.com')).map((m) => m.subject), ['First', 'Second']);
  assert.deepEqual(await messages('nobody@example.com'), []);
  assert.equal((await fetch(`${base}/messages`)).status, 400);
});

test('AC-64.1 AC-64.2 a permissive batch keeps the accepted emails and names the refused ones by their place', async () => {
  const batch = [mail('b1@example.com'), mail('b2-undeliverable@example.com'), mail('b3@example.com')];
  const response = await post('/emails/batch', batch, { 'x-batch-validation': 'permissive' });
  assert.equal(response.status, 200);
  const answer = await response.json();
  assert.equal(answer.data.length, 2);
  assert.deepEqual(answer.errors.map((e) => e.index), [1]);
  assert.equal((await messages('b1@example.com')).length, 1);
  assert.equal((await messages('b2-undeliverable@example.com')).length, 0);
  assert.equal((await messages('b3@example.com')).length, 1);
});

test('AC-64.2 a strict batch with one refused address keeps nothing, as Resend does', async () => {
  const response = await post('/emails/batch', [mail('c1@example.com'), mail('c2-undeliverable@example.com')]);
  assert.equal(response.status, 422);
  assert.deepEqual(await messages('c1@example.com'), []);
});

test('AC-64.2 an undeliverable address is refused with the validation error and not kept', async () => {
  const response = await post('/emails', mail('Undeliverable-1@example.com'));
  assert.equal(response.status, 422);
  assert.equal((await response.json()).name, 'validation_error');
  assert.deepEqual(await messages('undeliverable-1@example.com'), []);
});

test('AC-64.4 a request without the test key is refused, and so is anything unreadable or unknown', async () => {
  const stranger = await post('/emails', mail('d@example.com'), { Authorization: 'Bearer re_a_real_key' });
  assert.equal(stranger.status, 401);
  assert.deepEqual(await messages('d@example.com'), []);
  assert.equal((await post('/emails', 'not json')).status, 422);
  assert.equal((await post('/emails', { subject: 'no recipient' })).status, 422);
  assert.equal((await post('/emails/batch', mail('d@example.com'))).status, 422);
  assert.equal((await post('/domains', {})).status, 404);
  assert.equal((await fetch(base)).status, 404);
});

test('AC-64.4 nothing it received is written to its log', () => {
  assert.deepEqual(lines, []);
});
