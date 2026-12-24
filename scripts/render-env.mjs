#!/usr/bin/env node
// Renders the .env from the GitHub environment's secrets ('production'; 'test' for a test server, DEPLOY_ENVIRONMENT) (Slice 09, PRD §6).
//
//   (umask 077; node scripts/render-env.mjs > "$RUNNER_TEMP/env-payload")
//   node scripts/render-env.mjs --check   (test-server.yml, before Azure is touched: validates only, prints nothing)
//
// The payload goes to stdout and the caller redirects it, so the script opens no path taken from its input (SonarCloud
// S8707); it refuses to print to a terminal, where the secrets would be shown.
//
// Runs in the deploy job before any image is built, so a missing or invalid secret fails the deploy before the VPS
// is touched. The payload is read by deploy/apply-env.sh on the VPS over SSH stdin:
//   line 1: sha256 of DATA_ENCRYPTION_KEY, line 2: sha256 of POSTGRES_PASSWORD (for the "must never change" guards),
//   then the .env body. Messages name a secret, never its value.
import { createHash } from 'node:crypto';
import { pathToFileURL } from 'node:url';

export const REQUIRED = ['DOMAIN', 'POSTGRES_PASSWORD', 'POSTGRES_APP_PASSWORD', 'ADMIN_EMAIL', 'ADMIN_PASSWORD', 'DATA_ENCRYPTION_KEY', 'GRAFANA_ADMIN_PASSWORD'];
export const OPTIONAL = ['RESEND_API_KEY', 'EMAIL_FROM'];
// Set by the deploy job itself, not secrets.
const IMAGE = ['IMAGE_REPO', 'IMAGE_TAG'];

const present = (env, name) => (env[name] ?? '') !== '';
// The GitHub environment the deploy runs in (deploy-app.yml passes it); only used in messages.
const environmentName = (env) => (env.DEPLOY_ENVIRONMENT ?? '') || 'production';

// Caddy reads DOMAIN as its site address and the api builds its public URL from it. A bare public host name is the only
// value that gets a Let's Encrypt certificate: "localhost" (or any name without a dot) makes Caddy serve only its
// internal-CA site, and the real name then fails the TLS handshake (production outage of 2026-12-07). A scheme, port or
// path would end up inside https://${DOMAIN}. IP addresses fail too: the last label must be letters (or a punycode
// TLD). Reserved suffixes (RFC 2606 / 6761 / 6762, ICANN's .internal) never get a public certificate either.
const PUBLIC_HOST = /^(?=.{1,253}$)(?:[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\.)+(?:[a-z]{2,63}|xn--[a-z0-9-]{1,59})$/i;
const RESERVED_TLD = /\.(?:localhost|local|internal|test|invalid|example)$/i;

// Known only to the deploy job (DOMAIN comes from Terraform for a test server), so the early check leaves them out.
const DEPLOY_ONLY = new Set(['DOMAIN', ...IMAGE]);

/**
 * Returns one message per problem; an empty array means the secrets can be rendered. `early` is the check test-server.yml
 * runs before Azure is touched: the same rules, without the values only the deploy job has.
 */
export function validateSecrets(env, { early = false } = {}) {
  const errors = [];
  for (const name of [...REQUIRED, ...IMAGE].filter((n) => !early || !DEPLOY_ONLY.has(n))) {
    if (!present(env, name)) errors.push(`${name} is missing or empty in the GitHub '${environmentName(env)}' environment.`);
  }
  if (present(env, 'RESEND_API_KEY') && !present(env, 'EMAIL_FROM')) {
    errors.push('EMAIL_FROM is required when RESEND_API_KEY is set (an address on a domain verified in Resend).');
  }
  for (const name of [...REQUIRED, ...OPTIONAL, ...IMAGE]) {
    // A line break would end the .env entry early and smuggle in a second one.
    if (/[\r\n]/.test(env[name] ?? '')) errors.push(`${name} must not contain a line break.`);
  }
  if (present(env, 'DOMAIN') && (!PUBLIC_HOST.test(env.DOMAIN) || RESERVED_TLD.test(env.DOMAIN))) {
    errors.push('DOMAIN must be the public host name only, for example hr.example.com: no scheme, port, path or spaces, not localhost or a reserved name such as .local.');
  }
  // The passwords are embedded in the API connection strings, where ';' separates the keys.
  for (const name of ['POSTGRES_PASSWORD', 'POSTGRES_APP_PASSWORD']) {
    if ((env[name] ?? '').includes(';')) errors.push(`${name} must not contain ';'.`);
  }
  // The api refuses to start unless the key decodes to 32 bytes (AesGcmFieldProtector.FromBase64Key), and by then the
  // deploy has already replaced the running api. This is stricter on purpose (no whitespace, only the form
  // `openssl rand -base64 32` prints): the sha256 guard of AC-09.7 compares the exact string, so it must be stored exactly.
  if (present(env, 'DATA_ENCRYPTION_KEY') && !/^[A-Za-z0-9+/]{43}=$/.test(env.DATA_ENCRYPTION_KEY)) {
    errors.push('DATA_ENCRYPTION_KEY must be a base64-encoded 32-byte key, as `openssl rand -base64 32` prints it.');
  }
  // With one shared password, whoever holds the restricted role's could sign in as the owner, whom row-level security
  // does not stop (AC-30.17).
  if (present(env, 'POSTGRES_APP_PASSWORD') && env.POSTGRES_APP_PASSWORD === env.POSTGRES_PASSWORD) {
    errors.push('POSTGRES_APP_PASSWORD must differ from POSTGRES_PASSWORD.');
  }
  return errors;
}

/**
 * Quotes a value for a Docker Compose .env file so it is read back unchanged: inside double quotes Compose
 * unescapes \\ and \" and interpolates $, so those three are escaped (proven by a `docker compose config` round trip).
 */
export function quoteEnvValue(value) {
  return `"${value.replace(/[\\"$]/g, (c) => `\\${c}`)}"`;
}

const sha256 = (value) => createHash('sha256').update(value, 'utf8').digest('hex');

/** The payload for deploy/apply-env.sh; call only after validateSecrets returned no errors. */
export function renderPayload(env) {
  const names = [...REQUIRED, ...OPTIONAL.filter((n) => present(env, n)), ...IMAGE];
  const body = names.map((n) => `${n}=${quoteEnvValue(env[n])}`).join('\n');
  return `${sha256(env.DATA_ENCRYPTION_KEY)}\n${sha256(env.POSTGRES_PASSWORD)}\n${body}\n`;
}

/** Writes the payload to `stdout` (with `--check`, only validates and writes nothing); returns the exit code. */
export function main(stdout, args = []) {
  if (args.includes('--check')) {
    const errors = validateSecrets(process.env, { early: true });
    for (const e of errors) console.error(`::error::${e}`);
    return errors.length > 0 ? 1 : 0;
  }
  if (stdout.isTTY) {
    console.error('render-env: redirect stdout to a file (umask 077); it carries the secrets.');
    return 2;
  }
  const errors = validateSecrets(process.env);
  if (errors.length > 0) {
    for (const e of errors) console.error(`::error::${e}`);
    return 1;
  }
  stdout.write(renderPayload(process.env));
  console.error(`Rendered the ${environmentName(process.env)} .env payload.`);
  return 0;
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  process.exitCode = main(process.stdout, process.argv.slice(2));
}
