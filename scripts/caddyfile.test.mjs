// The web server's log must not contain what stands behind the "?" of an address (AC-52.11) nor a link token (slice 61).
// These tests run the expressions of the Caddyfile; CI's e2e job checks the log of the real web server.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readdirSync, readFileSync } from 'node:fs';

const read = (path) => readFileSync(new URL(`../${path}`, import.meta.url), 'utf8');
const TOKEN = 'aZ09_-bcdefghijklmnopqrstuvwxyzABCDEFGHIJKL';
const ID = '0193f1c2-7b1e-7c3a-9d55-1f2e3d4c5b6a';

/** What the web server writes for a value of the given field: the field's own expression from the Caddyfile, applied to it. */
function logged(field, value) {
  const [, options] = /^\{\r?\n([\s\S]*?)^\}/m.exec(read('Caddyfile')) ?? [];
  assert.ok(options, 'the Caddyfile starts with a global options block');
  assert.match(options, /log \{\s*format filter \{/);
  const line = options.split(/\r?\n/).find((text) => text.trim().startsWith(`${field} regexp `));
  const [, expression, replacement] = /regexp "([^"]*)" "([^"]*)"$/.exec(line ?? '') ?? [];
  assert.ok(expression, `${field} has no filter`);
  // Go writes the "ignore case" flag inside the expression and a group as ${1}; the rest is the same in JavaScript.
  const pattern = new RegExp(expression.replace(/^\(\?i\)/, ''), expression.startsWith('(?i)') ? 'gi' : 'g');
  return value.replace(pattern, replacement.replace('${1}', '$1'));
}

const address = (value) => logged('request>uri', value);
const referrer = (value) => logged('request>headers>Referer', value);

test('TOKEN has the length of a real link token', () => {
  assert.match(read('backend/src/CoreSuite.SharedKernel/LinkToken.cs'), /SizeBytes = 32;/);
  assert.equal(TOKEN.length, Buffer.alloc(32).toString('base64url').length);
});

test('AC-52.11 the query of the address and of the referring page is left out', () => {
  assert.equal(address('/api/admin/employees?search=jane&page=2'), '/api/admin/employees');
  assert.equal(address(`/account/reset-password?userId=${ID}&token=abc`), '/account/reset-password');
  assert.equal(referrer('https://localhost/employees?site=1'), 'https://localhost/employees');
});

test('AC-61.1 the token of a portal link is cut from the address and the referring page, and the rest stays readable', () => {
  assert.equal(address(`/api/public/candidates/${TOKEN}/identity`), '/api/public/candidates//identity');
  assert.equal(address(`/api/public/hs/${TOKEN}/acknowledgements/${ID}/content`), `/api/public/hs//acknowledgements/${ID}/content`);
  assert.equal(address(`/api/public/hs/${TOKEN}?x=1`), '/api/public/hs/');
  assert.equal(referrer(`https://localhost/onboard/${TOKEN}`), 'https://localhost/onboard/');
  // Shortened by a line break in an email, encoded by a mail program, or typed in capitals.
  for (const token of [TOKEN.slice(0, 30), TOKEN.replace('_', '%5F'), `%20${TOKEN}`]) {
    assert.equal(address(`/API/Public/Candidates/${token}/health`), '/API/Public/Candidates//health');
    assert.equal(address(`/Onboard/${token}`), '/Onboard/');
  }
});

test('AC-61.1 AC-61.2 an address without a secret stays as it is; a token in an unknown place is cut', () => {
  for (const path of [`/api/admin/candidates/${ID}/health-details`, '/api/health', '/connect/token', '/assets/index-Bx3k_9aZ.js']) {
    assert.equal(address(path), path);
  }
  assert.equal(address(`/api/other/${TOKEN}/x`), '/api/other//x');
  assert.doesNotMatch(address(`/onboard%2F${TOKEN}`), /bcdef|GHIJ/);
});

test('AC-61.4 every page and public route with a token in its address is covered, also for a short token', () => {
  const root = new URL('../frontend/src/routes/', import.meta.url);
  const pages = readdirSync(root, { recursive: true })
    .map((file) => file.replaceAll('\\', '/'))
    .filter((file) => file.includes('$token') && file.endsWith('.tsx'))
    // "_portal/onboard.$token.tsx" is the page /onboard/$token: a folder starting with "_" is not part of the address.
    .map((file) => `/${file.replace(/\.tsx$/, '').replace(/(^|\/)_[^/]+\//g, '$1').replaceAll('.', '/')}`);
  assert.ok(pages.length >= 3, 'the portal pages were not found');

  const source = new URL('../backend/src/', import.meta.url);
  const routes = readdirSync(source, { recursive: true })
    .filter((file) => file.endsWith('Controller.cs') && !/[\\/](?:bin|obj)[\\/]/.test(file))
    .flatMap((file) => [...readFileSync(new URL(file.replaceAll('\\', '/'), source), 'utf8').matchAll(/\[Route\(([^)\n]*)\)\]/g)])
    .filter(([, route]) => route.includes('{token}'))
    .map(([, route]) => route.replace(/^RoutePrefix \+ "/, '/api/public').replace(/"$/, ''));
  assert.ok(routes.length >= 3, 'the public routes were not found');
  // This test reads the token from the [Route] of a controller only, so it may stand nowhere else.
  for (const file of readdirSync(source, { recursive: true }).filter((name) => /\.cs(?:html)?$/.test(name) && !/[\\/](?:bin|obj)[\\/]/.test(name))) {
    const text = readFileSync(new URL(file.replaceAll('\\', '/'), source), 'utf8');
    assert.doesNotMatch(text, /(?:\[Http\w+\(|@page |\.Map\w+\().*\{token/i, `${file}: put the token into the controller's [Route]`);
  }

  for (const path of [...pages, ...routes]) {
    const [before] = path.split(/\$token|\{token\}/);
    assert.equal(address(path.replace(/\$token|\{token\}/, 'short')), before, path);
    assert.equal(referrer(`https://localhost${path.replace(/\$token|\{token\}/, 'short')}`), `https://localhost${before}`, path);
  }
});
