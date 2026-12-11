import assert from 'node:assert/strict';
import { describe, it } from 'node:test';
import { checkObservability, main } from './check-observability.mjs';

const json = (body, status = 200) => ({ ok: status < 400, status, json: async () => body });
const metric = (value) => json({ data: { result: value === undefined ? [] : [{ value: [0, String(value)] }] } });
const logs = (count) => json({ data: { result: count === 0 ? [] : [{ values: Array.from({ length: count }, () => ['1', 'x']) }] } });

const FOUR_RULES = json([{}, {}, {}, {}]);
const DASHBOARD = json([{ uid: 'coresuite-api' }]);

/** A fake Grafana: answers each path from its queue (the last answer repeats). */
function fakeGrafana({ metrics, entries, rules = [FOUR_RULES], dashboards = [DASHBOARD] }) {
  const calls = [];
  const next = (queue) => (queue.length > 1 ? queue.shift() : queue[0]);
  const fetchFn = async (url, init) => {
    calls.push({ url, auth: init.headers.Authorization });
    if (url.includes('/uid/prometheus/')) return next(metrics);
    if (url.includes('/uid/loki/')) return next(entries);
    if (url.includes('/api/v1/provisioning/alert-rules')) return next(rules);
    if (url.includes('/api/search?')) return next(dashboards);
    return json({}, 404);
  };
  return { fetchFn, calls };
}

const run = (grafana, attempts = 3) =>
  checkObservability({ fetchFn: grafana.fetchFn, baseUrl: 'http://grafana', password: 'pw', attempts, delayMs: 0, now: () => 0 });

describe('checkObservability', () => {
  it('AC-18.17 passes when the request metric and the startup entry are present', async () => {
    const grafana = fakeGrafana({ metrics: [metric(3)], entries: [logs(1)] });
    assert.deepEqual(await run(grafana), []);
    assert.ok(grafana.calls.every((c) => c.auth === `Basic ${Buffer.from('admin:pw').toString('base64')}`));
    assert.ok(grafana.calls.some((c) => c.url.startsWith('http://grafana/api/datasources/proxy/uid/prometheus/api/v1/query?')));
    assert.ok(grafana.calls.some((c) => c.url.startsWith('http://grafana/api/datasources/proxy/uid/loki/loki/api/v1/query_range?')));
  });

  it('AC-18.17 retries until data arrives, through errors and empty answers', async () => {
    const grafana = fakeGrafana({ metrics: [json({}, 502), metric(undefined), metric(1)], entries: [logs(0), logs(2)] });
    assert.deepEqual(await run(grafana), []);
  });

  it('AC-18.17 AC-18.11 AC-18.13 names each check that never passed', async () => {
    assert.deepEqual(await run(fakeGrafana({ metrics: [metric(0)], entries: [logs(1)] })), ['metrics in Prometheus']);
    assert.deepEqual(await run(fakeGrafana({ metrics: [metric(5)], entries: [logs(0)] })), ['startup entry in Loki']);
    assert.deepEqual(
      await run(fakeGrafana({ metrics: [metric(5)], entries: [logs(1)], rules: [json([{}, {}])], dashboards: [json([{ uid: 'other' }])] })),
      ['alert rules in Grafana', 'dashboard in Grafana'],
    );
  });
});

describe('main', () => {
  const capture = () => {
    const lines = [];
    return { lines, out: { log: (m) => lines.push(m), error: (m) => lines.push(m) } };
  };

  it('AC-18.17 refuses to run without the Grafana password', async () => {
    const { lines, out } = capture();
    assert.equal(await main({}, out, async () => metric(1)), 1);
    assert.deepEqual(lines, ['GRAFANA_ADMIN_PASSWORD is not set.']);
  });

  it('AC-18.17 exits 1 and names what is missing when the data never arrives', async () => {
    const { lines, out } = capture();
    const grafana = fakeGrafana({ metrics: [metric(undefined)], entries: [logs(0)], rules: [json([])] });
    const code = await main({ GRAFANA_ADMIN_PASSWORD: 'pw' }, out, grafana.fetchFn, { attempts: 2, delayMs: 0 });
    assert.equal(code, 1);
    assert.deepEqual(lines, ['Observability check failed: no metrics in Prometheus, no startup entry in Loki, no alert rules in Grafana.']);
  });

  it('AC-18.17 exits 0 on success and never prints the password', async () => {
    const { lines, out } = capture();
    const grafana = fakeGrafana({ metrics: [metric(1)], entries: [logs(1)] });
    assert.equal(await main({ GRAFANA_ADMIN_PASSWORD: 'secret-pw', GRAFANA_URL: 'http://g' }, out, grafana.fetchFn), 0);
    assert.ok(lines.every((l) => !l.includes('secret-pw')));
  });
});
