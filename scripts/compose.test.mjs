import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { test } from 'node:test';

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
