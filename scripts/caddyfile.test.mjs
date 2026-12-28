// The web server's error log must not contain what stands behind the "?" of an address (AC-52.11).
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';

const caddyfile = readFileSync(new URL('../Caddyfile', import.meta.url), 'utf8');

test('AC-52.11 Caddy logs a failed request without the query of its address and of the referring page', () => {
  const [, options] = /^\{\r?\n([\s\S]*?)^\}/m.exec(caddyfile) ?? [];
  assert.ok(options, 'the Caddyfile starts with a global options block');
  assert.match(options, /log \{\s*format filter \{/);
  // Each field is cut from the first "?" to the end.
  assert.match(options, /^\s*request>uri regexp "\\\?\.\*\$" ""$/m);
  assert.match(options, /^\s*request>headers>Referer regexp "\\\?\.\*\$" ""$/m);
});
