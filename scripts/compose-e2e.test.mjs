// Slice 64: what the browser test stack may change in docker-compose.yml, and that its mailbox stays out of production.
import assert from 'node:assert/strict';
import { readdirSync, readFileSync } from 'node:fs';
import { test } from 'node:test';
import { block } from './compose-text.mjs';
import { PORT, TEST_KEY } from './e2e-mailbox.mjs';

const readFromRoot = (path) => readFileSync(new URL(`../${path}`, import.meta.url), 'utf8');
const compose = readFromRoot('docker-compose.yml');
const services = () => block(compose, 0, 'services');

test('AC-19.10 AC-32.10 AC-64.5 AC-64.9 the E2E override changes the per-IP caps, the email settings and adds the mailbox, nothing else', () => {
  const settings = readFromRoot('docker-compose.e2e.yml')
    .split(/\r?\n/)
    .filter((line) => line.trim() !== '' && !line.trim().startsWith('#'));
  // With the indentation: it says which service a setting belongs to.
  assert.deepEqual(settings, [
    'services:',
    '  api:',
    '    environment:',
    '      RateLimiting__IpLookupsPerMinute: "1000"',
    '      RateLimiting__IpUploadsPerMinute: "1000"',
    '      RateLimiting__IpWritesPerMinute: "1000"',
    '      RateLimiting__SignInsPerMinute: "1000"',
    '      Resend__ApiKey: coresuite-e2e-mailbox',
    '      Resend__From: no-reply@example.com',
    '  grafana:',
    '    environment:',
    '      GF_SMTP_ENABLED: "false"',
    '      GF_SMTP_PASSWORD: ""',
    '      GF_SMTP_FROM_ADDRESS: ""',
    '  mailbox:',
    '    image: node:24-alpine',
    '    command: ["node", "/mailbox.mjs"]',
    '    user: node',
    '    read_only: true',
    '    cap_drop: [ALL]',
    '    security_opt: ["no-new-privileges:true"]',
    '    mem_limit: 128m',
    '    volumes:',
    '      - ./scripts/e2e-mailbox.mjs:/mailbox.mjs:ro',
    '    ports:',
    '      - "127.0.0.1::8025"',
  ]);
  assert.doesNotMatch(compose, /RateLimiting__/);
});

test('AC-64.5 every setting that takes the real email key or sender is a fixed value in the E2E stack', () => {
  // Read from the production file, so a new container that is given the key fails here until the override covers it.
  const override = block(readFromRoot('docker-compose.e2e.yml'), 0, 'services');
  const found = [];
  let service;
  for (const line of services().split(/\r?\n/)) {
    service = /^ {2}([\w-]+):$/.exec(line)?.[1] ?? service;
    if (!line.trim().startsWith('#') && /RESEND_API_KEY|EMAIL_FROM/.test(line)) found.push([service, /^ {6}(\w+):/.exec(line)?.[1]]);
  }
  assert.deepEqual(found, [
    ['api', 'Resend__ApiKey'],
    ['api', 'Resend__From'],
    ['grafana', 'GF_SMTP_ENABLED'],
    ['grafana', 'GF_SMTP_PASSWORD'],
    ['grafana', 'GF_SMTP_FROM_ADDRESS'],
  ]);
  for (const [name, setting] of found) {
    const value = new RegExp(`^ {6}${setting}: (.+)$`, 'm').exec(block(override, 2, name))?.[1];
    assert.ok(value, `${name} ${setting} is not set in the override`);
    assert.ok(!value.includes('$'), `${name} ${setting} takes a value of the machine`);
  }
});

test('AC-64.6 AC-64.8 the mailbox has the key and the address of the code, the image the project builds with, and is in no deployed file', () => {
  const sender = readFromRoot('backend/src/CoreSuite.SharedKernel/ResendEmailSender.cs');
  assert.equal(/const string TestMailboxKey = "([^"]+)"/.exec(sender)?.[1], TEST_KEY);
  assert.equal(/const string TestMailboxUrl = "([^"]+)"/.exec(sender)?.[1], `http://mailbox:${PORT}/`);
  assert.match(readFromRoot('frontend/Dockerfile'), /^FROM node:24-alpine AS build$/m);
  const deployed = readdirSync(new URL('../deploy', import.meta.url)).filter((name) => /\.(?:sh|service|timer)$/.test(name)).map((name) => `deploy/${name}`);
  assert.ok(deployed.length > 0);
  const files = ['docker-compose.yml', 'Caddyfile', '.env.example', 'frontend/Dockerfile', 'backend/src/CoreSuite.Api/Dockerfile', '.github/workflows/deploy.yml', '.github/workflows/deploy-app.yml', ...deployed];
  for (const file of files) assert.doesNotMatch(readFromRoot(file), /mailbox/i, file);
});

test('AC-64.5 AC-64.8 both runs read the port of the mailbox, and CI makes sure that no email setting of the machine gets in', () => {
  const runner = readFromRoot('scripts/e2e.mjs');
  assert.match(runner, /RESEND_API_KEY: '', EMAIL_FROM: ''/);
  assert.match(runner, /'port', 'mailbox', '8025'/);
  const job = block(block(readFromRoot('.github/workflows/ci.yml'), 0, 'jobs'), 2, 'e2e');
  assert.match(job, /RESEND_API_KEY=ci-email-marker EMAIL_FROM=ci-email-marker@example\.com docker compose config/);
  assert.match(job, /E2E_MAILBOX_URL="http:\/\/\$\(cd \.\. && docker compose port mailbox 8025\)"/);
});

test('AC-64.17 the backup and the restore run on the production file alone: backup.sh reports to Resend itself, restore.sh refuses a stack with email on', () => {
  const job = block(block(readFromRoot('.github/workflows/ci.yml'), 0, 'jobs'), 2, 'e2e');
  const steps = job.split(/^ {6}- /m).filter((step) => step.startsWith('name: '));
  const from = steps.findIndex((step) => step.startsWith('name: Switch to the production stack'));
  const to = steps.findIndex((step) => step.startsWith('name: Check the restored data'));
  assert.ok(from > 0 && to > from + 3);
  for (const step of steps.slice(from, to + 1)) assert.match(step, /^ {10}COMPOSE_FILE: docker-compose\.yml$/m, step.split('\n')[0]);
  assert.match(steps[from], /up -d --no-build --remove-orphans/);
});

test('the E2E override is used by CI and scripts/e2e.mjs, and the deploy never copies it to the VPS', () => {
  const ci = readFromRoot('.github/workflows/ci.yml');
  assert.match(block(block(ci, 0, 'jobs'), 2, 'e2e'), /^ {6}COMPOSE_FILE:\s*docker-compose\.yml:docker-compose\.e2e\.yml$/m);
  assert.doesNotMatch(readFromRoot('.github/workflows/deploy.yml'), /docker-compose\.e2e\.yml/);
  assert.doesNotMatch(readFromRoot('.github/workflows/deploy-app.yml'), /docker-compose\.e2e\.yml/);
  assert.match(readFromRoot('scripts/e2e.mjs'), /'-f', 'docker-compose\.yml', '-f', 'docker-compose\.e2e\.yml'/);
});
