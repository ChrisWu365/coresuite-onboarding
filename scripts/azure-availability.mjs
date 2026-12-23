// Which regions the signed-in Azure subscription may use for the chosen VM sizes, and its free vCPU quota there
// (Slice 43, AC-43.16; used by azure-prices.mjs). Read-only `az` calls with the human's own `az login`; Spot capacity
// itself is not published anywhere and is only known when `terraform apply` asks for the VM. Node built-ins only.
import { spawnSync } from 'node:child_process';

const REGION = /^[a-z0-9]+$/;
const ARGUMENT = /^[A-Za-z0-9_.-]+$/;
const USAGE_REGIONS = 5;

/** Runs `az` with arguments that are plain names, so none can change the command; never throws for a failed run. */
export function runAz(args) {
  const bad = args.find((arg) => !ARGUMENT.test(arg));
  if (bad !== undefined) throw new Error(`"${bad}" is not a plain az argument.`);
  const options = { encoding: 'utf8', maxBuffer: 1024 ** 3, windowsHide: true };
  // On Windows az is a batch file (az.cmd), which only a shell can start; the check above keeps the line fixed.
  const result = process.platform === 'win32'
    ? spawnSync(['az.cmd', ...args].join(' '), { ...options, shell: true })
    : spawnSync('az', args, options);
  if (result.error) return { status: 1, stdout: '', stderr: result.error.message };
  return { status: result.status, stdout: result.stdout, stderr: result.stderr };
}

function parsed(result, what) {
  if (result.status !== 0) throw new Error(`${what} failed: ${String(result.stderr).trim()}`);
  return JSON.parse(result.stdout);
}

const lower = (list) => (list ?? []).map((value) => String(value).toLowerCase());

/** The SKU entry of `size` that Azure offers in `region` without a subscription restriction, or undefined. */
function usableSku(skus, size, region) {
  return skus.find((sku) => sku.name === size
    && lower(sku.locations).includes(region)
    && !(sku.restrictions ?? []).some((r) => r.type === 'Location' && r.reasonCode === 'NotAvailableForSubscription'
      && lower(r.restrictionInfo?.locations ?? r.values).includes(region)));
}

function freeCores(usage, name) {
  const entry = usage.find((u) => String(u.name?.value).toLowerCase() === name.toLowerCase());
  return entry ? Number(entry.limit) - Number(entry.currentValue) : null;
}

const minKnown = (a, b) => (a === null || b === null ? null : Math.min(a, b));

/**
 * `regions` cheapest first. Returns null when az is not signed in. Otherwise `restricted` lists, per region, the sizes
 * the subscription may not use there (all of them where the subscription is not registered for the region), and `quota` the free vCPUs (regular: the lower of the size's family and the region's `cores`; Spot: lowPriorityCores)
 * for the five cheapest regions where at least one size is usable; an unknown quota is null, never 0.
 */
export function checkAvailability({ az, sizes, regions }) {
  const bad = regions.find((region) => !REGION.test(region));
  if (bad !== undefined) throw new Error(`"${bad}" is not a region name.`);
  if (az(['account', 'show', '-o', 'json']).status !== 0) return null;
  // One call for every size and region: list-usage per region is slow, list-skus per region would be too.
  const skus = parsed(az(['vm', 'list-skus', '--resource-type', 'virtualMachines', '--all', '-o', 'json']), 'az vm list-skus');
  const restricted = Object.fromEntries(regions.map((region) => [region, sizes.filter((size) => !usableSku(skus, size, region))]));
  const quota = {};
  for (const region of regions.filter((r) => restricted[r].length < sizes.length)) {
    if (Object.keys(quota).length === USAGE_REGIONS) break;
    const result = az(['vm', 'list-usage', '--location', region, '-o', 'json']);
    // Some regions (australiacentral2, for one) are open only on request: list-skus still lists the size there, and
    // only list-usage reveals that the subscription cannot use the region. Any other failure stops the report.
    if (result.status !== 0 && String(result.stderr).includes('NoRegisteredProviderFound')) {
      restricted[region] = [...sizes];
      continue;
    }
    const usage = parsed(result, `az vm list-usage --location ${region}`);
    quota[region] = Object.fromEntries(sizes.filter((size) => !restricted[region].includes(size)).map((size) => [size, {
      // A regular VM needs room in both its family's quota and the region's total.
      regular: minKnown(freeCores(usage, usableSku(skus, size, region).family ?? ''), freeCores(usage, 'cores')),
      spot: freeCores(usage, 'lowPriorityCores'),
    }]));
  }
  return { restricted, quota };
}

/** The quota table and the closing note, as lines of text. */
export function formatQuota(quota) {
  const rows = [['Region', 'Size', 'Free vCPUs regular', 'Free vCPUs Spot']];
  for (const [region, sizes] of Object.entries(quota)) {
    for (const [size, free] of Object.entries(sizes)) rows.push([region, size, free.regular ?? '—', free.spot ?? '—'].map(String));
  }
  const widths = rows[0].map((_, i) => Math.max(...rows.map((row) => row[i].length)));
  return [
    ...rows.map((row) => row.map((cell, i) => cell.padEnd(widths[i])).join('  ').trimEnd()),
    '',
    'Spot capacity is only known when terraform apply creates the VM: if Azure has none, apply fails with its message;',
    'run it again later, in another region, or with -var spot=false (deploy/README.md, "Test server with Terraform").',
  ];
}
