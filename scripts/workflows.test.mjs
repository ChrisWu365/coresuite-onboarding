// Slice 44: text checks of the GitHub workflows (in the style of compose.test.mjs). They hold the rules that keep a
// test-server run away from production and keep every action pinned.
import assert from 'node:assert/strict';
import { readdirSync, readFileSync } from 'node:fs';
import { test } from 'node:test';
import { OPTIONAL } from './render-env.mjs';

const dir = new URL('../.github/workflows/', import.meta.url);
const read = (name) => readFileSync(new URL(name, dir), 'utf8');
const names = readdirSync(dir).filter((f) => f.endsWith('.yml'));

/** The text of one block with the given key at the given indent, up to the next line at that indent or less. */
function block(text, indent, key) {
  const lines = text.split(/\r?\n/);
  const start = lines.findIndex((line) => line === `${' '.repeat(indent)}${key}:`);
  assert.notEqual(start, -1, `${key} not found`);
  const end = lines.findIndex(
    (line, i) => i > start && line.trim() !== '' && !line.trim().startsWith('#') && line.search(/\S/) <= indent,
  );
  return lines.slice(start, end === -1 ? undefined : end).join('\n');
}

test('AC-44.13 only test-server.yml uses the test environment, and it never uses production', () => {
  for (const name of names) {
    const text = read(name);
    assert.equal(/environment:\s*test\b/.test(text), name === 'test-server.yml', `${name}: environment test`);
  }
  assert.doesNotMatch(read('test-server.yml'), /environment:\s*production/);
  assert.match(read('deploy.yml'), /environment:\s*production/);
});

test('AC-44.10 id-token: write appears only in the terraform job of test-server.yml', () => {
  for (const name of names) {
    const hits = (read(name).match(/id-token:\s*write/g) ?? []).length;
    assert.equal(hits, name === 'test-server.yml' ? 1 : 0, `${name}: id-token: write`);
  }
  const jobs = block(read('test-server.yml'), 0, 'jobs');
  assert.match(block(jobs, 2, 'terraform'), /id-token:\s*write/);
  assert.doesNotMatch(block(jobs, 2, 'deploy'), /id-token/);
});

test('AC-44.10 no Azure client secret is used: the sign-in is OIDC', () => {
  const text = read('test-server.yml');
  assert.match(text, /ARM_USE_OIDC:\s*['"]?true/);
  assert.doesNotMatch(text, /ARM_CLIENT_SECRET|ARM_ACCESS_KEY|azure\/login/);
});

test('AC-44.4 test-server.yml runs one at a time and never cancels a running one', () => {
  const concurrency = block(read('test-server.yml'), 0, 'concurrency');
  assert.match(concurrency, /group:\s*test-server\s*$/m);
  assert.match(concurrency, /cancel-in-progress:\s*false/);
});

test('AC-44.7 the schedule destroys at 23:00 New Zealand time (cron 10:00 UTC)', () => {
  const text = read('test-server.yml');
  assert.match(text, /cron:\s*'0 10 \* \* \*'/);
  assert.match(text, /github\.event_name == 'schedule'/);
});

test('AC-44.5 AC-44.1 test-server.yml has an up/down choice, a spot input that defaults to true, and deploys only after up', () => {
  const text = read('test-server.yml');
  assert.match(block(block(text, 4, 'inputs'), 6, 'action'), /type:\s*choice[\s\S]*- up[\s\S]*- down/);
  assert.match(block(block(text, 4, 'inputs'), 6, 'spot'), /type:\s*boolean[\s\S]*default:\s*true/);
  const deploy = block(block(text, 0, 'jobs'), 2, 'deploy');
  assert.match(deploy, /needs:\s*terraform/);
  assert.match(deploy, /uses:\s*\.\/\.github\/workflows\/deploy-app\.yml/);
  assert.match(deploy, /environment:\s*test/);
  assert.match(deploy, /action == 'up'/);
  // A called workflow sees no secrets, not even its own job's environment secrets, unless the caller passes them.
  assert.match(deploy, /secrets:\s*inherit/);
});

test('AC-44.9 the settings are checked before Terraform is installed or run, so before Azure is touched', () => {
  const steps = block(block(block(read('test-server.yml'), 0, 'jobs'), 2, 'terraform'), 4, 'steps');
  const check = steps.indexOf('node scripts/check-env.mjs');
  assert.notEqual(check, -1);
  assert.ok(check < steps.indexOf('hashicorp/setup-terraform'), 'the check comes before setup-terraform');
  assert.ok(check < steps.indexOf('terraform init'), 'the check comes before terraform init');
  // The same format rules as the deploy (a bad key, equal passwords), so a wrong secret never costs a VM.
  const formats = steps.indexOf('node scripts/render-env.mjs --check');
  assert.notEqual(formats, -1);
  assert.ok(formats < steps.indexOf('hashicorp/setup-terraform'), 'the format check comes before setup-terraform');
});

test('AC-44.14 deploy.yml is a caller of deploy-app.yml, keeps its input, its concurrency and production', () => {
  const caller = read('deploy.yml');
  assert.match(caller, /uses:\s*\.\/\.github\/workflows\/deploy-app\.yml/);
  assert.match(caller, /environment:\s*production/);
  assert.match(block(block(caller, 0, 'jobs'), 2, 'deploy'), /secrets:\s*inherit/);
  assert.match(block(caller, 4, 'inputs'), /sha:/);
  const concurrency = block(caller, 0, 'concurrency');
  assert.match(concurrency, /group:\s*deploy-production/);
  assert.match(concurrency, /cancel-in-progress:\s*false/);
  assert.doesNotMatch(caller, /ssh|docker/);
  const app = read('deploy-app.yml');
  assert.match(app, /^on:\s*\n\s+workflow_call:/m);
  for (const input of ['environment', 'sha', 'domain', 'known_hosts']) assert.match(block(block(app, 4, 'inputs'), 6, input), /type:\s*string/);
  assert.match(app, /environment:\s*\$\{\{\s*inputs\.environment\s*\}\}/);
  assert.match(app, /VPS_USER\s*\}\}|secrets\.VPS_USER\s*\|\|\s*vars\.VPS_USER/);
});

test('AC-44.16 infracost.yml runs only for changes under deploy/terraform/', () => {
  const on = block(read('infracost.yml'), 0, 'on');
  const paths = [...on.matchAll(/paths:\s*\[(.*)\]/g)].map((m) => m[1]);
  assert.equal(paths.length, 2, 'push and pull_request each have paths');
  for (const p of paths) assert.equal(p.trim(), "'deploy/terraform/**'");
  assert.match(block(on, 2, 'push'), /branches:\s*\[main\]/);
  assert.match(on, /pull_request:/);
});

test('AC-44.15 infracost.yml reports to the run summary and updates one pull request comment', () => {
  const text = read('infracost.yml');
  assert.match(text + readFileSync(new URL('../scripts/infracost-diff.sh', import.meta.url), 'utf8'), /GITHUB_STEP_SUMMARY/);
  assert.match(text, /infracost comment github[\s\S]*--behavior=update/);
  assert.match(text, /secrets\.INFRACOST_API_KEY/);
  assert.match(text, /pull-requests:\s*write/);
  assert.equal((text.match(/pull-requests:\s*write/g) ?? []).length, 1);
});

test('every external action is pinned to a full commit SHA', () => {
  for (const name of names) {
    for (const [, ref] of read(name).matchAll(/^\s*(?:-\s+)?uses:\s*(\S+)/gm)) {
      if (ref.startsWith('./')) continue;
      assert.match(ref, /@[0-9a-f]{40}$/, `${name}: ${ref}`);
    }
  }
});

test('workflows run repository shell scripts through bash (the files are not executable in git)', () => {
  for (const name of names) {
    for (const line of read(name).split(/\r?\n/)) {
      assert.doesNotMatch(line, /^\s*(?:-\s+)?(?:run:\s*)?(?:\.\/)?(?:scripts|deploy)\/\S+\.sh\b/, `${name}: ${line.trim()}`);
    }
  }
  assert.match(read('infracost.yml'), /run: bash scripts\/infracost-diff\.sh before/);
});

test('AC-44.9 the names check-env asks for are the names the README tells the human to create in the test environment', () => {
  const text = read('test-server.yml');
  const checked = [...text.matchAll(/node scripts\/check-env\.mjs (.+)$/gm)].flatMap((m) => m[1].trim().split(/\s+/)).sort();
  const readme = readFileSync(new URL('../deploy/README.md', import.meta.url), 'utf8');
  const created = [...readme.matchAll(/gh (?:variable|secret) set (\w+) --env test/g)].map((m) => m[1]).sort();
  // Email is optional on a test server: the README explains its secrets, and a run without them must not stop.
  assert.deepEqual(created.filter((name) => OPTIONAL.includes(name)), [...OPTIONAL].sort());
  assert.deepEqual(checked, created.filter((name) => !OPTIONAL.includes(name)));
  // Each checked name is mapped from the environment's own variable or secret of the same name.
  for (const name of checked) assert.match(text, new RegExp(`${name}: \\$\\{\\{ (vars|secrets)\\.${name} \\}\\}`), name);
});

test('AC-44.3 a missing state is not an error: the removal summary uses state pull and the state-summary script', () => {
  const text = read('test-server.yml');
  assert.match(text, /terraform state pull/);
  assert.doesNotMatch(text, /terraform state list/);
  assert.match(text, /node "\$GITHUB_WORKSPACE\/scripts\/state-summary\.mjs"/);
});

test('AC-44.18 down leaves the run command to Azure: it is taken out of the state, only when there, before destroy', () => {
  const text = read('test-server.yml');
  const step = text.slice(text.indexOf('- name: Delete the server'), text.indexOf('\n  deploy:'));
  const address = 'azurerm_virtual_machine_run_command.host_key';
  const guard = step.indexOf(`grep -qxF '${address}'`);
  const remove = step.indexOf(`terraform state rm ${address}`);
  const destroy = step.indexOf('terraform destroy');
  assert.ok(guard !== -1 && guard < remove && remove < destroy, 'guarded state rm before destroy');
  // The address is the one host-key.tf declares, so a rename there cannot leave this step looking for nothing.
  const hostKey = readFileSync(new URL('../deploy/terraform/test-server/host-key.tf', import.meta.url), 'utf8');
  assert.match(hostKey, /^resource "azurerm_virtual_machine_run_command" "host_key" \{$/m);
});

test('AC-44.15 infracost prices both trees from their own root with the same relative path, as an upper bound', () => {
  const script = readFileSync(new URL('../scripts/infracost-diff.sh', import.meta.url), 'utf8');
  assert.match(script, /cd "\$before"/);
  assert.doesNotMatch(script, /--path "\$before/);
  const vars = readFileSync(new URL('../deploy/terraform/test-server/infracost.tfvars', import.meta.url), 'utf8');
  assert.match(vars, /^spot\s*=\s*false/m);
  for (const [, file] of vars.matchAll(/_file\s*=\s*"([^"]+)"/g)) assert.ok(!file.startsWith('/') && !file.includes(':'), file);
});

test('AC-50.9 the outside check is off until OUTSIDE_CHECK is on; a run by hand always checks', () => {
  const text = read('outside-check.yml');
  const on = block(text, 0, 'on');
  assert.match(on, /cron:\s*'7,37 \* \* \* \*'/);
  assert.match(on, /workflow_dispatch:/);
  assert.doesNotMatch(on, /push|pull_request/);
  assert.match(text, /^ {4}if: vars\.OUTSIDE_CHECK == 'on' \|\| github\.event_name == 'workflow_dispatch'$/m);
  assert.match(text, /^ {10}node scripts\/outside-check\.mjs$/m);
});

test('AC-50.10 AC-50.11 the outside check reads its secrets from the monitoring environment only, and never fetches a host key itself', () => {
  const text = read('outside-check.yml');
  assert.match(text, /environment:\n {6}name: monitoring\n {6}deployment: false/);
  const used = [...text.matchAll(/secrets\.(\w+)/g)].map((m) => m[1]).sort();
  assert.deepEqual(used, ['BACKUP_LIST_SSH_KEY', 'DOMAIN', 'VPS_HOST', 'VPS_KNOWN_HOSTS', 'VPS_USER']);
  assert.match(text, /^permissions:\n {2}contents: read$/m);
  assert.doesNotMatch(text, /ssh-keyscan|StrictHostKeyChecking|set -x|vars\.(?!OUTSIDE_CHECK\b)/);
  for (const name of names.filter((n) => n !== 'outside-check.yml')) assert.doesNotMatch(read(name), /name: monitoring/, name);
});

test('AC-50.13 the README names every secret of the check, the switch, the test message, and what is not seen', () => {
  const readme = readFileSync(new URL('../deploy/README.md', import.meta.url), 'utf8');
  const used = [...read('outside-check.yml').matchAll(/secrets\.(\w+)/g)].map((m) => m[1]).sort();
  const created = [...readme.matchAll(/gh secret set (\w+) --env monitoring/g)].map((m) => m[1]).sort();
  assert.deepEqual(created, used);
  assert.match(readme, /gh variable set OUTSIDE_CHECK --body on`/);
  assert.match(readme, /gh variable set OUTSIDE_CHECK --body off`/);
  assert.match(readme, /Contact points → Operator email → Test/);
  assert.match(readme, /It does not see a database that is down/);
});

test('AC-50.10 the list key is limited in its own line on the server, whatever version of backup-serve.sh is there', () => {
  const script = readFileSync(new URL('../deploy/bootstrap-vps.sh', import.meta.url), 'utf8');
  assert.match(script, /restrict,command=\\"SSH_ORIGINAL_COMMAND=list bash \$1\/coresuite\/backup-serve\.sh\\" \$2 coresuite-backup-list/);
});

test('CI runs for a change of the deploy README, which the tests of this file read', () => {
  const on = block(read('ci.yml'), 0, 'on');
  for (const event of ['push', 'pull_request']) {
    const paths = /paths:\s*\[(.*)\]/.exec(block(on, 2, event))?.[1].split(',').map((p) => p.trim().replaceAll("'", ''));
    // The last matching pattern decides, so the README has to come after the exclusion of every Markdown file.
    assert.deepEqual(paths, ['**', '!docs/**', '!**/*.md', 'deploy/README.md'], event);
  }
});

test('slice 53: every backend test runs in exactly one shard, and a hanging one is named', () => {
  const job = block(read('ci.yml'), 2, 'backend-tests');
  const shards = [...job.matchAll(/- shard: (\S+)\n\s+project: (\S+)\n\s+filter: (.+)/g)];
  const filters = Object.fromEntries(shards.map((m) => [m[1], m[3].trim()]));
  for (const [, shard, project] of shards) {
    assert.equal(project, shard === 'unit' ? 'backend/CoreSuite.slnx' : 'backend/tests/CoreSuite.IntegrationTests', shard);
  }
  assert.equal(filters.unit, 'Collection!=onboarding&Collection!=workforce&Collection!=compliance');
  assert.equal(filters.onboarding, 'Collection=onboarding');
  assert.equal(filters.workforce, 'Collection=workforce');
  const [, people] = /^Collection=compliance&\((.+)\)$/.exec(filters['compliance-people']) ?? [];
  assert.ok(people, 'the first part names its classes');
  // "not (a or b)" is "not a and not b": the second part names its classes without those of the first, the third is the exact rest.
  const not = (terms) => terms.split('|').map((term) => term.replace('~', '!~')).join('&');
  const [, data, without] = /^Collection=compliance&\(([^)]+)\)&(.+)$/.exec(filters['compliance-data']) ?? [];
  assert.ok(data, 'the second part names its classes');
  // Only this form is negated by not(); another operator would pass through and break the partition.
  for (const term of [...people.split('|'), ...data.split('|')]) {
    assert.match(term, /^FullyQualifiedName~\.\w+$/);
  }
  assert.equal(without, not(people));
  assert.equal(filters['compliance-platform'], `Collection=compliance&${not(people)}&${not(data)}`);
  assert.equal(Object.keys(filters).length, 6);
  assert.match(job, /--blame-hang-timeout 5m/);
});
