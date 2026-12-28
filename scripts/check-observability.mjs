#!/usr/bin/env node
// Proves that metrics and logs reach their stores on a running stack (Slice 18, AC-18.17), and that Grafana loaded
// the provisioned alert rules, their email contact and the dashboard (AC-18.11, AC-18.13, AC-50.12). Run after the E2E specs:
//
//   GRAFANA_ADMIN_PASSWORD=... node scripts/check-observability.mjs
//
// Prometheus and Loki publish no port, so both are queried through Grafana's data source proxy on the loopback
// address, the same path an operator's dashboard takes. Only fetch is used: no child process. The password is never
// printed. Exits 0 when both checks pass, 1 otherwise.
import { pathToFileURL } from 'node:url';

export const REQUEST_METRIC = 'sum(http_server_request_duration_seconds_count{job="coresuite-api"})';
export const DISK_METRIC = 'node_filesystem_size_bytes{job="disk",mountpoint="/disk"}';
// The startup summary entry of AC-18.5, which every api start writes.
export const STARTUP_LOGS = '{service_name="coresuite-api"} |= "CoreSuite API started"';

const sleep = (ms) => new Promise((resolve) => setTimeout(resolve, ms));

/** True when Prometheus answers the query with a value above zero. */
async function isPositive(get, query) {
  const body = await get(`/api/datasources/proxy/uid/prometheus/api/v1/query?query=${encodeURIComponent(query)}`);
  const sample = body?.data?.result?.[0]?.value?.[1];
  return sample !== undefined && Number(sample) > 0;
}

/** True when Loki holds at least one startup entry from the last hour. */
export async function hasStartupLog(get, nowMs) {
  const start = BigInt(nowMs - 60 * 60 * 1000) * 1_000_000n;
  const body = await get(
    `/api/datasources/proxy/uid/loki/loki/api/v1/query_range?query=${encodeURIComponent(STARTUP_LOGS)}&start=${start}&limit=1`,
  );
  return (body?.data?.result ?? []).some((stream) => (stream.values ?? []).length > 0);
}

/** True when Grafana loaded the five provisioned alert rules (a broken rule file would load none). */
export async function hasAlertRules(get) {
  const rules = await get('/api/v1/provisioning/alert-rules');
  return Array.isArray(rules) && rules.length === 5;
}

/** True when Grafana loaded the operator's email contact, and sends every alert there (its own default does not). */
export async function hasAlertEmail(get) {
  const contacts = await get('/api/v1/provisioning/contact-points');
  const policy = await get('/api/v1/provisioning/policies');
  return Array.isArray(contacts) && contacts.some((c) => c.uid === 'operator-email') && policy?.receiver === 'Operator email';
}

/** True when Grafana loaded the provisioned dashboard. */
export async function hasDashboard(get) {
  const hits = await get(`/api/search?query=${encodeURIComponent('CoreSuite API')}`);
  return Array.isArray(hits) && hits.some((hit) => hit.uid === 'coresuite-api');
}

/**
 * Retries the checks until they pass or the attempts run out (metrics are exported every 15 s, logs in batches).
 * Returns the names of the checks that never passed; an empty array means success.
 */
export async function checkObservability({ fetchFn, baseUrl, password, attempts = 12, delayMs = 10_000, now = Date.now }) {
  const auth = `Basic ${Buffer.from(`admin:${password}`).toString('base64')}`;
  const get = async (path) => {
    const response = await fetchFn(`${baseUrl}${path}`, { headers: { Authorization: auth } });
    if (!response.ok) throw new Error(`Grafana answered ${response.status} for ${path.split('?')[0]}`);
    return response.json();
  };
  const pending = new Map([
    ['metrics in Prometheus', () => isPositive(get, REQUEST_METRIC)],
    ['disk metric in Prometheus', () => isPositive(get, DISK_METRIC)],
    ['startup entry in Loki', () => hasStartupLog(get, now())],
    ['alert rules in Grafana', () => hasAlertRules(get)],
    ['alert email in Grafana', () => hasAlertEmail(get)],
    ['dashboard in Grafana', () => hasDashboard(get)],
  ]);
  for (let attempt = 1; attempt <= attempts && pending.size > 0; attempt++) {
    for (const [name, check] of [...pending]) {
      try {
        if (await check()) pending.delete(name);
      } catch {
        // Grafana or a data source still starting: try again on the next attempt.
      }
    }
    if (pending.size > 0 && attempt < attempts) await sleep(delayMs);
  }
  return [...pending.keys()];
}

/** Reads the environment, runs the checks and returns the exit code. */
export async function main(env, out, fetchFn = fetch, retry = {}) {
  if (!env.GRAFANA_ADMIN_PASSWORD) {
    out.error('GRAFANA_ADMIN_PASSWORD is not set.');
    return 1;
  }
  const missing = await checkObservability({
    fetchFn,
    baseUrl: env.GRAFANA_URL ?? 'http://127.0.0.1:3000',
    password: env.GRAFANA_ADMIN_PASSWORD,
    ...retry,
  });
  if (missing.length > 0) {
    out.error(`Observability check failed: no ${missing.join(', no ')}.`);
    return 1;
  }
  out.log('Observability check passed: request and disk metrics in Prometheus, startup entry in Loki, alert rules, alert email and dashboard in Grafana.');
  return 0;
}

if (import.meta.url === pathToFileURL(process.argv[1] ?? '').href) {
  process.exitCode = await main(process.env, console);
}
