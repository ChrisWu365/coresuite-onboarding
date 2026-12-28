import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { test } from 'node:test';

// Static checks of the Grafana provisioning files (Slice 18). That Grafana actually loads them, and that metrics and
// logs arrive, is proven against the running stack by scripts/check-observability.mjs in the CI e2e job (AC-18.17).
const read = (path) => readFileSync(new URL(`../observability/${path}`, import.meta.url), 'utf8');

test('AC-18.11 Grafana provisions the Prometheus and Loki data sources under the uids everything else uses', () => {
  const datasources = read('grafana/provisioning/datasources/datasources.yml');
  assert.match(datasources, /uid: prometheus\n\s+type: prometheus\n\s+access: proxy\n\s+url: http:\/\/prometheus:9090/);
  assert.match(datasources, /uid: loki\n\s+type: loki\n\s+access: proxy\n\s+url: http:\/\/loki:3100/);
  assert.match(read('grafana/provisioning/dashboards/dashboards.yml'), /path: \/var\/lib\/grafana\/dashboards/);
});

test('AC-18.11 the CoreSuite API dashboard has the agreed panels and log search', () => {
  const dashboard = JSON.parse(read('grafana/dashboards/coresuite-api.json'));
  assert.equal(dashboard.title, 'CoreSuite API');
  const titles = dashboard.panels.map((p) => p.title);
  assert.deepEqual(titles, [
    'Request rate by route', '5xx ratio', 'p95 latency by route', 'Runtime memory', 'Emails sent / failed (since the api started)', 'API logs',
  ]);
  const logs = dashboard.panels.find((p) => p.type === 'logs');
  assert.equal(logs.datasource.uid, 'loki');
  assert.match(logs.targets[0].expr, /service_name="coresuite-api"/);
  const panel = (title) => dashboard.panels.find((p) => p.title === title);
  // With no errors every point is 0; without a fixed range Grafana stretched that flat line over a 0-10,000 % axis.
  assert.deepEqual(panel('5xx ratio').fieldConfig.defaults, { unit: 'percentunit', min: 0, custom: { axisSoftMax: 0.05 } });
  // Every restart is a new instance series; one api runs at a time, so max() joins them without doubling the overlap.
  assert.match(panel('Runtime memory').targets[0].expr, /^max\(dotnet_process_memory_working_set_bytes\{job="coresuite-api"\}\)$/);
});

test('AC-18.13 AC-50.5 the five alert rules have the agreed thresholds', () => {
  const rules = read('grafana/provisioning/alerting/rules.yml');
  const rule = (uid) => {
    const start = rules.indexOf(`- uid: ${uid}`);
    assert.notEqual(start, -1, `${uid} missing`);
    const next = rules.indexOf('- uid: ', start + 1);
    const text = rules.slice(start, next === -1 ? undefined : next);
    return { text, data: JSON.parse(/data: (\[.*\])/.exec(text)[1]) };
  };
  const threshold = (r) => r.data.find((d) => d.refId === 'C').model.conditions[0].evaluator;
  const expr = (r) => r.data.find((d) => d.refId === 'A').model.expr;

  const silent = rule('coresuite-api-silent');
  assert.match(expr(silent), /\[5m\]/);
  assert.deepEqual(threshold(silent), { type: 'lt', params: [1] });

  const errors = rule('coresuite-api-5xx');
  assert.match(expr(errors), /status_code=~"5\.\."\}\[10m\]/);
  assert.match(expr(errors), />= 20$/);
  assert.deepEqual(threshold(errors), { type: 'gt', params: [0.05] });

  const email = rule('coresuite-email-failed');
  // Growth over 15 minutes, counting a series that appeared inside the window with its whole value.
  assert.match(expr(email), /outcome="failed"\} offset 15m\) or \(.*unless .* offset 15m\)/);
  assert.deepEqual(threshold(email), { type: 'gt', params: [0] });

  const slow = rule('coresuite-api-slow');
  assert.match(expr(slow), /histogram_quantile\(0\.95, .*\[10m\]/);
  assert.deepEqual(threshold(slow), { type: 'gt', params: [2] });
  // Since it sends email (Slice 50): one slow request on a quiet site is not an alarm.
  assert.match(expr(slow), / and on\(\) sum\(increase\(.*\[10m\]\)\) >= 20$/);

  // Loki stops storing logs at 90%, so the warning comes before that.
  const disk = rule('coresuite-disk-full');
  assert.match(expr(disk), /^1 - node_filesystem_avail_bytes\{job="disk",mountpoint="\/disk"\} \/ node_filesystem_size_bytes\{job="disk",mountpoint="\/disk"\}$/);
  assert.deepEqual(threshold(disk), { type: 'gt', params: [0.8] });
  assert.match(disk.text, /^ {8}for: 10m$/m);

  // No rule picks its own receiver: all of them follow the one policy in notifications.yml.
  assert.doesNotMatch(rules, /contactPoints|policies|notification_settings/);
});

test('AC-50.4 a check that cannot be read is an alert: errors in every rule, and missing data in the disk rule', () => {
  const rules = read('grafana/provisioning/alerting/rules.yml');
  assert.equal((rules.match(/^ {6}- uid: /gm) ?? []).length, 5);
  assert.equal((rules.match(/^ {8}execErrState: Error$/gm) ?? []).length, 5);
  assert.match(rules.slice(rules.indexOf('- uid: coresuite-disk-full')), /^ {8}noDataState: Alerting$/m);
});

test('AC-50.1 AC-50.3 alerts go to ADMIN_EMAIL, wait 2 minutes, and repeat every 12 hours', () => {
  const file = read('grafana/provisioning/alerting/notifications.yml');
  assert.match(file, /^ {4}receivers:\n {6}- uid: operator-email\n {8}type: email\n {8}settings:\n {10}addresses: \$ADMIN_EMAIL$/m);
  const name = /^ {4}name: (.+)$/m.exec(file)[1];
  assert.match(file, new RegExp(`^ {4}receiver: ${name}$`, 'm'));
  assert.match(file, /group_wait: 2m\n {4}group_interval: 5m\n {4}repeat_interval: 12h/);
  // Rules that fail together (Prometheus down) all carry alertname DatasourceError, so this groups them into one email.
  assert.match(file, /group_by: \[grafana_folder, alertname\]/);
  assert.doesNotMatch(file, /disableResolveMessage: true/);
});

test('AC-50.5 Prometheus scrapes the disk metric every minute', () => {
  assert.match(read('prometheus.yml'), /^ {2}- job_name: disk\n {4}scrape_interval: 1m\n {4}static_configs:\n {6}- targets: \['node_exporter:9100'\]$/m);
});
