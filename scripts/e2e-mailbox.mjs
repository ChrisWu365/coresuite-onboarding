#!/usr/bin/env node
// The mailbox of the browser test stack (Slice 64): stands in for the two Resend endpoints the api uses and keeps what it
// receives in memory, so a test can open the link of an invitation. It runs only as the service `mailbox` of
// docker-compose.e2e.yml and is in no deployed file. It holds sign-in links, so it logs nothing it receives.
//
//   POST /emails          one email, as https://resend.com/docs/api-reference/emails/send-email
//   POST /emails/batch    up to 100; with `x-batch-validation: permissive` the good ones are kept
//   GET  /messages?to=    the emails of one address, oldest first (for the tests; not part of Resend)
//
// An address that contains "undeliverable" is refused, the same word as in the backend's RecordingEmailSender. There is no
// daily limit and no `x-resend-daily-quota` header, as on a paid plan: a whole run sends more than the free plan allows, and
// the limit is tested in the backend (EmailQuotaTests, BulkQuotaOutboxTests).

import { randomUUID } from 'node:crypto';
import { createServer } from 'node:http';
import { argv } from 'node:process';
import { pathToFileURL } from 'node:url';

/** ResendSettings.TestMailboxKey; compose-e2e.test.mjs compares the two. */
export const TEST_KEY = 'coresuite-e2e-mailbox';
export const PORT = 8025;

const list = (value) => [value ?? []].flat();
const attachmentOf = ({ filename, content }) => ({ filename, size: Buffer.from(content ?? '', 'base64').length });
const refused = (email) => list(email?.to).length === 0 || list(email.to).some((to) => String(to).toLowerCase().includes('undeliverable'));
const invalid = { statusCode: 422, name: 'validation_error', message: 'Invalid `to` field.' };

async function readJson(request) {
  const chunks = [];
  for await (const chunk of request) chunks.push(chunk);
  try {
    return JSON.parse(Buffer.concat(chunks).toString('utf8'));
  } catch {
    return undefined;
  }
}

export function createMailbox() {
  const kept = [];

  function keep(email) {
    const { from, subject, text } = email;
    const id = randomUUID();
    kept.push({ id, to: list(email.to), from, replyTo: list(email.reply_to), subject, text, attachments: list(email.attachments).map((attachment) => attachmentOf(attachment)) });
    return { id };
  }

  function sendOne(email) {
    return refused(email) ? [422, invalid] : [200, keep(email)];
  }

  function sendBatch(emails, permissive) {
    if (!Array.isArray(emails) || emails.length === 0 || emails.length > 100) return [422, invalid];
    const errors = emails.flatMap((email, index) => (refused(email) ? [{ index, message: invalid.message }] : []));
    if (errors.length > 0 && !permissive) return [422, invalid];
    return [200, { data: emails.filter((email) => !refused(email)).map((email) => keep(email)), errors }];
  }

  function read(to) {
    if (!to) return [400, { message: 'Ask for one address: /messages?to=' }];
    const wanted = to.toLowerCase();
    return [200, kept.filter((email) => email.to.some((address) => address.toLowerCase() === wanted))];
  }

  async function answer(request) {
    const url = new URL(request.url, 'http://localhost');
    const route = `${request.method} ${url.pathname}`;
    if (route === 'GET /messages') return read(url.searchParams.get('to'));
    if (route !== 'POST /emails' && route !== 'POST /emails/batch') return [404, { message: 'Not found' }];
    // A real key never belongs here: refusing it shows a wrong set-up at once.
    if (request.headers.authorization !== `Bearer ${TEST_KEY}`) return [401, { statusCode: 401, name: 'restricted_api_key', message: 'Not the test key.' }];
    const body = await readJson(request);
    return url.pathname === '/emails' ? sendOne(body) : sendBatch(body, request.headers['x-batch-validation'] === 'permissive');
  }

  return createServer((request, response) => {
    answer(request).then(
      ([status, body]) => response.writeHead(status, { 'Content-Type': 'application/json' }).end(JSON.stringify(body)),
      (error) => {
        // The kind only: the message could hold part of an email.
        console.error(`The test mailbox failed: ${error?.name}`);
        response.destroy();
      },
    );
  });
}

if (argv[1] && import.meta.url === pathToFileURL(argv[1]).href) {
  createMailbox().listen(PORT);
  // Process 1 of a container gets no default signal handling: without this, stopping the stack waits 10 seconds.
  process.on('SIGTERM', () => process.exit(0));
}
