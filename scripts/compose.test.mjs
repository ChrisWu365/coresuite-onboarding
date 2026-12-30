import assert from 'node:assert/strict';
import { readdirSync, readFileSync } from 'node:fs';
import { test } from 'node:test';
import { PORT, TEST_KEY } from './e2e-mailbox.mjs';

const compose = readFileSync(new URL('../docker-compose.yml', import.meta.url), 'utf8');

/** The text of one top-level block (services entry or `networks:`), up to the next sibling. */
function block(text, indent, name) {
  const lines = text.split(/\r?\n/);
  const pad = ' '.repeat(indent);
  const start = lines.findIndex((line) => line === `${pad}${name}:`);
  assert.notEqual(start, -1, `${name} not found`);
  const end = lines.findIndex(
    (line, i) => i > start && line.trim() !== '' && !line.trim().startsWith('#') && line.search(/\S/) <= indent,
  );
  return lines.slice(start, end === -1 ? undefined : end).join('\n');
}

test('AC-12.17 the converter is a pinned sidecar on an internal network, reachable only by the api', () => {
  const gotenberg = block(block(compose, 0, 'services'), 2, 'gotenberg');
  const tag = /image:\s*gotenberg\/gotenberg:(\S+)/.exec(gotenberg)?.[1];
  assert.ok(tag && tag !== 'latest', 'image tag must be pinned');
  assert.match(gotenberg, /mem_limit:\s*512m/);
  assert.doesNotMatch(gotenberg, /^\s*ports:/m);
  assert.match(gotenberg, /--webhook-disable/);
  assert.match(gotenberg, /--chromium-disable-routes/);
  const networks = [...block(gotenberg, 4, 'networks').matchAll(/^\s+- (\S+)/gm)].map((m) => m[1]);
  assert.deepEqual(networks, ['converter']);
  assert.match(block(compose, 0, 'networks'), /converter:\s*\n\s+internal:\s*true/);

  const api = block(block(compose, 0, 'services'), 2, 'api');
  assert.match(api, /Gotenberg__Url:\s*http:\/\/gotenberg:3000/);
  assert.match(api, /- converter/);
  assert.match(api, /- default/);
});

test('AC-30.6 the api works as the restricted database role and has the owner only as a separate connection', () => {
  const api = block(block(compose, 0, 'services'), 2, 'api');
  assert.match(api, /ConnectionStrings__Default:.*Username=coresuite_app;Password=\$\{POSTGRES_APP_PASSWORD:\?/);
  assert.match(api, /ConnectionStrings__Owner:.*Username=coresuite;Password=\$\{POSTGRES_PASSWORD\}/);
});

test('AC-61.8 no container is restarted because the database is down: the api has no container health check', () => {
  // /api/health includes the database. As a container health check it would make every tool that restarts unhealthy containers
  // restart the api for as long as the database is down.
  assert.doesNotMatch(block(block(compose, 0, 'services'), 2, 'api'), /healthcheck:/);
  assert.doesNotMatch(compose, /api\/health|autoheal/);
});

const services = () => block(compose, 0, 'services');
const serviceNames = () => [...services().matchAll(/^ {2}([a-z_]+):\s*$/gm)].map((m) => m[1]);
const networksOf = (service) => [...block(service, 4, 'networks').matchAll(/^\s+- (\S+)/gm)].map((m) => m[1]);

test('AC-18.15 every service caps its Docker log at 10 MB x 3 json-file files', () => {
  assert.match(compose, /^x-logging: &default-logging\n {2}driver: json-file\n {2}options:\n {4}max-size: "10m"\n {4}max-file: "3"$/m);
  const names = serviceNames();
  assert.deepEqual(names, ['postgres', 'gotenberg', 'api', 'web', 'prometheus', 'node_exporter', 'loki', 'grafana']);
  for (const name of names) {
    assert.match(block(services(), 2, name), /^ {4}logging: \*default-logging$/m, `${name} has no log cap`);
  }
});

test('AC-18.15 Prometheus, Loki and Grafana are pinned, limited, restarted and on the internal observability network', () => {
  const images = {
    prometheus: { image: 'prom/prometheus', memory: '256m' },
    loki: { image: 'grafana/loki', memory: '256m' },
    grafana: { image: 'grafana/grafana', memory: '512m' },
  };
  for (const [name, { image, memory }] of Object.entries(images)) {
    const service = block(services(), 2, name);
    const tag = new RegExp(`image:\\s*${image}:(\\S+)`).exec(service)?.[1];
    assert.ok(tag && /^v?\d+\.\d+\.\d+$/.test(tag), `${name} image tag must be a pinned version`);
    // Anchored at the service's key indent, so a commented-out line does not count.
    assert.match(service, new RegExp(`^ {4}mem_limit:\\s*${memory}$`, 'm'), `${name} memory limit must be ${memory}`);
    assert.match(service, /restart:\s*unless-stopped/);
    assert.ok(networksOf(service).includes('observability'), `${name} is not on observability`);
  }
  assert.match(block(compose, 0, 'networks'), /observability:\s*\n\s+internal:\s*true/);
  assert.ok(networksOf(block(services(), 2, 'api')).includes('observability'));
});

test('AC-18.14 Prometheus and Loki publish no port; Grafana only on the loopback address and is not on default', () => {
  for (const name of ['prometheus', 'loki']) {
    const service = block(services(), 2, name);
    assert.doesNotMatch(service, /^\s*ports:/m, `${name} publishes a port`);
    assert.deepEqual(networksOf(service), ['observability']);
  }
  const grafana = block(services(), 2, 'grafana');
  const ports = [...block(grafana, 4, 'ports').matchAll(/^\s+- "?([^"\s]+)"?/gm)].map((m) => m[1]);
  assert.deepEqual(ports, ['127.0.0.1:${GRAFANA_PORT:-3000}:3000']);
  assert.deepEqual(networksOf(grafana), ['observability', 'grafana_ui']);
  assert.doesNotMatch(readFileSync(new URL('../Caddyfile', import.meta.url), 'utf8'), /grafana|:3000/);
});

test('the web ports are published on every address by default, and on 127.0.0.1 only in the CI e2e job', () => {
  const ports = [...block(block(services(), 2, 'web'), 4, 'ports').matchAll(/^\s+- "([^"]+)"/gm)].map((m) => m[1]);
  assert.deepEqual(ports, ['${WEB_HOST_IP:-}:80:80', '${WEB_HOST_IP:-}:443:443', '${WEB_HOST_IP:-}:443:443/udp']);
  const ci = readFileSync(new URL('../.github/workflows/ci.yml', import.meta.url), 'utf8');
  assert.match(block(block(ci, 0, 'jobs'), 2, 'e2e'), /^ {6}WEB_HOST_IP: 127\.0\.0\.1$/m);
  for (const name of ['deploy.yml', 'deploy-app.yml', 'test-server.yml']) {
    const workflow = readFileSync(new URL(`../.github/workflows/${name}`, import.meta.url), 'utf8');
    assert.doesNotMatch(workflow, /WEB_HOST_IP/, `${name} must publish on every address`);
  }
});

test('AC-18.12 Grafana takes its admin password from GRAFANA_ADMIN_PASSWORD, with anonymous access and sign-up off', () => {
  const grafana = block(services(), 2, 'grafana');
  assert.match(grafana, /GF_SECURITY_ADMIN_PASSWORD:\s*\$\{GRAFANA_ADMIN_PASSWORD:\?/);
  assert.match(grafana, /GF_AUTH_ANONYMOUS_ENABLED:\s*"false"/);
  assert.match(grafana, /GF_USERS_ALLOW_SIGN_UP:\s*"false"/);
});

test('AC-18.15 Grafana installs no default app plugins', () => {
  assert.match(block(services(), 2, 'grafana'), /^ {6}GF_PLUGINS_PREINSTALL_DISABLED:\s*"true"$/m);
});

test('AC-50.6 the disk exporter is pinned, limited, internal, and sees only an empty volume, read-only', () => {
  const exporter = block(services(), 2, 'node_exporter');
  assert.match(exporter, /image:\s*prom\/node-exporter:v\d+\.\d+\.\d+$/m);
  assert.match(exporter, /^ {4}mem_limit:\s*64m$/m);
  assert.match(exporter, /restart:\s*unless-stopped/);
  assert.doesNotMatch(exporter, /^\s*(?:ports|pid|privileged|network_mode|cap_add):/m);
  assert.deepEqual(networksOf(exporter), ['observability']);
  const volumes = [...block(exporter, 4, 'volumes').matchAll(/^\s+- (\S+)/gm)].map((m) => m[1]);
  assert.deepEqual(volumes, ['disk_probe:/disk:ro']);
  // Mounted nowhere else, so it stays empty: the exporter needs the file system behind it, not files.
  assert.equal((compose.match(/- disk_probe:/g) ?? []).length, 1);
  const command = [...block(exporter, 4, 'command').matchAll(/^\s+- (\S+)/gm)].map((m) => m[1]);
  assert.deepEqual(command, ['--collector.disable-defaults', '--collector.filesystem', '--collector.filesystem.mount-points-include=^/disk$$']);
});

test('AC-50.1 AC-50.2 Grafana sends email through Resend over TLS, and only when RESEND_API_KEY is set', () => {
  const grafana = block(services(), 2, 'grafana');
  const value = (name) => new RegExp(`^ {6}${name}: (.+)$`, 'm').exec(grafana)?.[1];
  assert.equal(value('GF_SMTP_ENABLED'), '${RESEND_API_KEY:+true}');
  // Port 465 is TLS from the first byte: the key never crosses the network in the clear.
  assert.equal(value('GF_SMTP_HOST'), 'smtp.resend.com:465');
  assert.equal(value('GF_SMTP_USER'), 'resend');
  assert.equal(value('GF_SMTP_PASSWORD'), '${RESEND_API_KEY:-}');
  // Grafana refuses to start on a bad address even with email off, so it gets one only together with a key.
  assert.equal(value('GF_SMTP_FROM_ADDRESS'), '${RESEND_API_KEY:+${EMAIL_FROM:-}}');
  assert.equal(value('ADMIN_EMAIL'), '${ADMIN_EMAIL}');
  // Says which server the email is about.
  assert.equal(value('GF_SMTP_FROM_NAME'), 'CoreSuite ${DOMAIN:-localhost}');
  assert.doesNotMatch(grafana, /GF_SMTP_SKIP_VERIFY/);
});

test('AC-18.3 Prometheus keeps 15 days and Loki 7 days', () => {
  assert.match(block(services(), 2, 'prometheus'), /--storage\.tsdb\.retention\.time=15d/);
  const loki = readFileSync(new URL('../observability/loki.yml', import.meta.url), 'utf8');
  assert.match(loki, /retention_period:\s*168h/);
  assert.match(loki, /retention_enabled:\s*true/);
});

const readFromRoot = (path) => readFileSync(new URL(`../${path}`, import.meta.url), 'utf8');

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
    service = /^ {2}(\w+):$/.exec(line)?.[1] ?? service;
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
  assert.match(sender, new RegExp(`UriBuilder\\(Uri\\.UriSchemeHttp, "mailbox", ${PORT}\\)`));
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

test('the backup and the restore run on the production file alone: backup.sh reports to Resend itself, restore.sh refuses a stack with email on', () => {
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

test('AC-60.20 the list of deleted companies has a volume of its own, which the api user may write and a restore never empties', () => {
  assert.match(compose, /^ {6}- deletions:\/app\/deletions$/m);
  assert.match(compose, /^ {2}deletions:$/m);
  const dockerfile = readFileSync(new URL('../backend/src/CoreSuite.Api/Dockerfile', import.meta.url), 'utf8');
  assert.match(dockerfile, /mkdir -p [^&]*\/app\/deletions && chown -R \$APP_UID:\$APP_UID [^\n]*\/app\/deletions/);
  const restore = readFileSync(new URL('../deploy/restore.sh', import.meta.url), 'utf8');
  assert.match(restore, /^for volume in storage keys; do$/m);
});
