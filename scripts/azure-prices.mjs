#!/usr/bin/env node
// Ranks Azure regions by the hourly price of the chosen VM sizes, Spot and regular, plus the monthly price of the test
// server's disk (Slice 43; deploy/README.md, "Test server with Terraform"). A report for the human, who then sets
// `location` in deploy/terraform/test-server; Terraform never picks the region itself.
//
//   node scripts/azure-prices.mjs [--sizes Standard_D2als_v6,Standard_D2ls_v5,Standard_B2s] [--currency USD]
//
// Prices are Linux pay-as-you-go list prices from the public Azure Retail Prices API (no sign-in). When `az` is signed
// in, the report also marks sizes the subscription may not use and shows the free vCPU quota (azure-availability.mjs).
// A missing price is shown as "—", never as 0. Exits 1 with a message when the price API or `az` fails.
import { pathToFileURL } from 'node:url';
import { checkAvailability, formatQuota, runAz } from './azure-availability.mjs';

const API = 'https://prices.azure.com/api/retail/prices';
const SIZE = /^Standard_[A-Za-z0-9_]+$/;
const CURRENCY = /^[A-Z]{3}$/;
const DEFAULT_SIZES = ['Standard_D2als_v6', 'Standard_D2ls_v5', 'Standard_B2s'];
// The test server's 30 GB Standard HDD is billed as an S4 disk (32 GiB).
const DISK_FILTER = "serviceName eq 'Storage' and productName eq 'Standard HDD Managed Disks' and skuName eq 'S4 LRS' and meterName eq 'S4 LRS Disk' and priceType eq 'Consumption'";

/** --sizes a,b and --currency XYZ; every value is checked, as it goes into the API's filter. */
export function parseArgs(argv) {
  const options = { sizes: DEFAULT_SIZES, currency: 'USD' };
  for (let i = 0; i < argv.length; i += 2) {
    const [name, value = ''] = [argv[i], argv[i + 1]];
    if (name === '--sizes') options.sizes = value.split(',').map((s) => s.trim()).filter(Boolean);
    else if (name === '--currency') options.currency = value;
    else throw new Error(`Unknown argument "${name}". Use --sizes <size,size> and --currency <code>.`);
  }
  const bad = options.sizes.find((size) => !SIZE.test(size));
  if (bad !== undefined || options.sizes.length === 0) throw new Error(`"${bad ?? ''}" is not a VM size such as Standard_D2ls_v5.`);
  if (!CURRENCY.test(options.currency)) throw new Error('--currency must be three capital letters, such as USD or NZD.');
  return options;
}

const query = (currency, filter) => `${API}?currencyCode='${currency}'&$filter=${encodeURIComponent(filter)}`;

/** The API's own links name the port (https://prices.azure.com:443/api/retail/prices?...); any other place is refused. */
function isPriceApi(link) {
  let url;
  try {
    url = new URL(link);
  } catch {
    return false;
  }
  return url.protocol === 'https:' && url.hostname === 'prices.azure.com' && url.port === '' && url.pathname === '/api/retail/prices';
}

/** Every item of a query, following NextPageLink; only links back to the price API are followed. */
async function getAll(url, fetch) {
  const items = [];
  for (let next = url; next;) {
    if (!isPriceApi(next)) throw new Error('The Azure price API sent an unexpected next-page link.');
    let response;
    try {
      response = await fetch(next);
    } catch (error) {
      throw new Error(`The Azure price API did not answer: ${error.message}`);
    }
    if (!response.ok) throw new Error(`The Azure price API did not answer (HTTP ${response.status}).`);
    const page = await response.json();
    items.push(...(page.Items ?? []));
    next = page.NextPageLink;
  }
  return items;
}

/** Keeps the newest price when the API lists one meter more than once. */
function put(map, key, item) {
  const old = map.get(key);
  if (!old || (item.effectiveStartDate ?? '') > (old.effectiveStartDate ?? '')) map.set(key, item);
}

/** Linux Spot and regular hourly prices per region and size, and the S4 disk's monthly price per region. */
export async function fetchPrices({ sizes, currency, fetch }) {
  const vm = new Map();
  for (const size of sizes) {
    const filter = `serviceName eq 'Virtual Machines' and armSkuName eq '${size}' and priceType eq 'Consumption'`;
    for (const item of await getAll(query(currency, filter), fetch)) {
      const linux = item.productName?.startsWith('Virtual Machines') && !item.productName.includes('Windows');
      // Low Priority is the retired predecessor of Spot.
      if (!linux || item.unitOfMeasure !== '1 Hour' || item.skuName.endsWith(' Low Priority')) continue;
      put(vm, `${item.armRegionName}|${size}|${item.skuName.endsWith(' Spot') ? 'spot' : 'regular'}`, item);
    }
  }
  const disk = new Map();
  for (const item of await getAll(query(currency, DISK_FILTER), fetch)) {
    if (item.unitOfMeasure === '1/Month') put(disk, item.armRegionName, item);
  }
  return { vm, disk };
}

/** One row per region with a VM price, cheapest first (by its cheapest size, Spot where Azure has a Spot price). */
export function buildReport({ vm, disk }, sizes) {
  const regions = [...new Set([...vm.keys()].map((key) => key.split('|')[0]))];
  const price = (key) => vm.get(key)?.retailPrice ?? null;
  const rows = regions.map((region) => ({
    region,
    sizes: Object.fromEntries(sizes.map((size) => [size, { spot: price(`${region}|${size}|spot`), regular: price(`${region}|${size}|regular`) }])),
    diskMonthly: disk.get(region)?.retailPrice ?? null,
  }));
  const cheapest = (row) => Math.min(...Object.values(row.sizes).map((p) => p.spot ?? p.regular ?? Infinity));
  return rows.sort((a, b) => cheapest(a) - cheapest(b) || a.region.localeCompare(b.region));
}

const money = (value, digits) => (value === null ? '—' : value.toFixed(digits));

function table(rows) {
  const widths = rows[0].map((_, i) => Math.max(...rows.map((row) => row[i].length)));
  return rows.map((row) => row.map((cell, i) => cell.padEnd(widths[i])).join('  ').trimEnd());
}

/** The whole report as text. */
export async function priceReport({ sizes, currency, fetch, az }) {
  const rows = buildReport(await fetchPrices({ sizes, currency, fetch }), sizes);
  const availability = checkAvailability({ az, sizes, regions: rows.map((row) => row.region) });
  const header = ['Region', ...sizes.flatMap((size) => [`${size} Spot/h`, `${size} regular/h`]), 'Disk S4/month', 'Notes'];
  const lines = table([header, ...rows.map((row) => {
    const restricted = availability?.restricted[row.region] ?? [];
    return [
      row.region,
      ...sizes.flatMap((size) => [money(row.sizes[size].spot, 4), money(row.sizes[size].regular, 4)]),
      money(row.diskMonthly, 2),
      restricted.length > 0 ? `not available to this subscription: ${restricted.join(', ')}` : '',
    ];
  })]);
  const out = [`Linux list prices in ${currency}, cheapest region first.`, '', ...lines, ''];
  if (availability) out.push(...formatQuota(availability.quota));
  else out.push('Availability check skipped: az is not signed in (az login), so sizes the subscription may not use are not marked.');
  return out.join('\n');
}

if (import.meta.url === pathToFileURL(process.argv[1] ?? '').href) {
  try {
    const { sizes, currency } = parseArgs(process.argv.slice(2));
    console.log(await priceReport({ sizes, currency, fetch: globalThis.fetch, az: runAz }));
  } catch (error) {
    console.error(error.message);
    process.exitCode = 1;
  }
}
