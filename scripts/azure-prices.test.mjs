// Slice 43: scripts/azure-prices.mjs, against a fake Retail Prices API and a fake `az`.
import { describe, it } from 'node:test';
import assert from 'node:assert/strict';
import { buildReport, fetchPrices, parseArgs, priceReport } from './azure-prices.mjs';
import { checkAvailability } from './azure-availability.mjs';

const vm = (region, size, skuName, price, productName = 'Virtual Machines Dlsv5 Series') => ({
  armRegionName: region, armSkuName: size, skuName, productName, retailPrice: price, unitOfMeasure: '1 Hour', type: 'Consumption',
});
const disk = (region, price) => ({ armRegionName: region, meterName: 'S4 LRS Disk', skuName: 'S4 LRS', retailPrice: price, unitOfMeasure: '1/Month' });

/** A price API that answers each query from `pages` (filter text to a list of pages); records the URLs asked. */
function fakeFetch(pages, status = 200, nextLink = (params) => `https://prices.azure.com:443/api/retail/prices?${params}`) {
  const asked = [];
  const fetch = async (url) => {
    asked.push(url);
    const u = new URL(url);
    const filter = u.searchParams.get('$filter');
    const page = Number(u.searchParams.get('page') ?? 0);
    const key = Object.keys(pages).find((k) => filter.includes(k));
    const list = pages[key] ?? [[]];
    u.searchParams.set('page', String(page + 1));
    const next = page + 1 < list.length ? nextLink(u.searchParams) : null;
    return { ok: status === 200, status, json: async () => ({ Items: list[page], NextPageLink: next }) };
  };
  return { fetch, asked };
}

const SIZE = 'Standard_D2ls_v5';
const pages = {
  [`armSkuName eq '${SIZE}'`]: [
    [vm('eastus', SIZE, 'D2ls v5', 0.085), vm('eastus', SIZE, 'D2ls v5 Spot', 0.012), vm('eastus', SIZE, 'D2ls v5 Low Priority', 0.017)],
    [vm('eastus', SIZE, 'D2ls v5 Spot', 0.5, 'Virtual Machines Dlsv5 Series Windows'), vm('westus', SIZE, 'D2ls v5', 0.07)],
  ],
  "meterName eq 'S4 LRS Disk'": [[disk('eastus', 1.536), disk('westus', 1.6)]],
};

/** A fake `az`: `answers` maps the first two arguments to what it prints, or to null for a failure. */
function fakeAz(answers) {
  const calls = [];
  const az = (args) => {
    calls.push(args.join(' '));
    const answer = answers[args.slice(0, 2).join(' ')] ?? answers[args.slice(0, 3).join(' ')];
    if (answer === undefined || answer === null) return { status: 1, stdout: '', stderr: 'Please run az login' };
    const value = typeof answer === 'function' ? answer(args) : answer;
    if (value?.error) return { status: 1, stdout: '', stderr: value.error };
    return { status: 0, stdout: JSON.stringify(value), stderr: '' };
  };
  return { az, calls };
}

describe('azure-prices.mjs', () => {
  it('AC-43.13 reads every page of Linux prices and ranks regions from cheapest to most expensive', async () => {
    const { fetch, asked } = fakeFetch(pages);
    const prices = await fetchPrices({ sizes: [SIZE], currency: 'USD', fetch });
    assert.equal(asked.length, 3, 'two pages for the size, one for the disk');
    assert.match(decodeURIComponent(asked[0]), /currencyCode='USD'/);
    assert.match(decodeURIComponent(asked[0]), /serviceName eq 'Virtual Machines' and armSkuName eq 'Standard_D2ls_v5' and priceType eq 'Consumption'/);
    const rows = buildReport(prices, [SIZE]);
    assert.deepEqual(rows.map((r) => r.region), ['eastus', 'westus']);
    assert.deepEqual(rows[0].sizes[SIZE], { spot: 0.012, regular: 0.085 }, 'the Windows and Low Priority prices are left out');
    assert.equal(rows[0].diskMonthly, 1.536);
  });

  it('AC-43.14 shows a missing Spot price as missing, never as zero', async () => {
    const { fetch } = fakeFetch(pages);
    const rows = buildReport(await fetchPrices({ sizes: [SIZE], currency: 'USD', fetch }), [SIZE]);
    assert.equal(rows[1].sizes[SIZE].spot, null);
    const text = await priceReport({ sizes: [SIZE], currency: 'USD', fetch, az: fakeAz({}).az });
    const westus = text.split('\n').find((line) => line.startsWith('westus'));
    assert.match(westus, /—/);
    assert.doesNotMatch(westus, /\b0\.0000\b/);
  });

  it('AC-43.14 says so when the price API does not answer', async () => {
    const { fetch } = fakeFetch(pages, 503);
    await assert.rejects(fetchPrices({ sizes: [SIZE], currency: 'USD', fetch }), /The Azure price API did not answer \(HTTP 503\)/);
    const unreachable = async () => { throw new Error('getaddrinfo ENOTFOUND'); };
    await assert.rejects(fetchPrices({ sizes: [SIZE], currency: 'USD', fetch: unreachable }), /The Azure price API did not answer: getaddrinfo ENOTFOUND/);
    for (const elsewhere of ['https://prices.azure.com.example.net/api/retail/prices?', 'http://prices.azure.com/api/retail/prices?', 'https://prices.azure.com:8443/api/retail/prices?']) {
      const { fetch: misled, asked } = fakeFetch(pages, 200, (params) => `${elsewhere}${params}`);
      await assert.rejects(fetchPrices({ sizes: [SIZE], currency: 'USD', fetch: misled }), /unexpected next-page link/);
      assert.equal(asked.length, 1, 'a link to another place is never fetched');
    }
  });

  it('AC-43.13 refuses sizes and currencies that are not plain names', () => {
    assert.deepEqual(parseArgs(['--sizes', 'Standard_B2s,Standard_D2ls_v5', '--currency', 'NZD']), { sizes: ['Standard_B2s', 'Standard_D2ls_v5'], currency: 'NZD' });
    assert.deepEqual(parseArgs([]).currency, 'USD');
    assert.throws(() => parseArgs(['--sizes', "Standard_B2s' or 1 eq 1"]), /not a VM size/);
    assert.throws(() => parseArgs(['--currency', 'usd;']), /three capital letters/);
    assert.throws(() => parseArgs(['--size', 'x']), /Unknown argument/);
  });

  it('AC-43.16 not signed in: prints the prices and says the availability check was skipped', async () => {
    const { fetch } = fakeFetch(pages);
    const { az, calls } = fakeAz({});
    const text = await priceReport({ sizes: [SIZE], currency: 'USD', fetch, az });
    assert.match(text, /eastus/);
    assert.match(text, /Availability check skipped: az is not signed in/);
    assert.deepEqual(calls, ['account show -o json']);
  });
});

describe('azure-availability.mjs', () => {
  const skus = [
    { name: SIZE, family: 'standardDLSv5Family', locations: ['eastus'], restrictions: [] },
    { name: SIZE, family: 'standardDLSv5Family', locations: ['westus'], restrictions: [{ type: 'Location', reasonCode: 'NotAvailableForSubscription', values: ['westus'], restrictionInfo: { locations: ['westus'] } }] },
    { name: 'Standard_D2ls_v5_other', family: 'x', locations: ['eastus'], restrictions: [] },
  ];
  const usage = (args) => (args[3] === 'eastus'
    ? [{ name: { value: 'standardDLSv5Family' }, currentValue: 2, limit: 10 }, { name: { value: 'lowPriorityCores' }, currentValue: 0, limit: 3 }, { name: { value: 'cores' }, currentValue: 4, limit: 10 }]
    : []);
  const signedIn = { 'account show': { id: 'x' }, 'vm list-skus': skus, 'vm list-usage': usage };

  it('AC-43.16 marks sizes the subscription may not use and shows free quota for usable regions', () => {
    const { az, calls } = fakeAz(signedIn);
    const result = checkAvailability({ az, sizes: [SIZE], regions: ['eastus', 'westus', 'northeurope'] });
    assert.deepEqual(result.restricted, { eastus: [], westus: [SIZE], northeurope: [SIZE] });
    assert.deepEqual(result.quota, { eastus: { [SIZE]: { regular: 6, spot: 3 } } }, 'regular: the lower of family (8) and regional cores (6)');
    assert.deepEqual(calls, [
      'account show -o json',
      'vm list-skus --resource-type virtualMachines --all -o json',
      'vm list-usage --location eastus -o json',
    ], 'one list-skus for every size, and list-usage only for usable regions');
  });

  it('AC-43.16 asks list-usage for the five cheapest usable regions only', () => {
    const regions = ['r1', 'r2', 'r3', 'r4', 'r5', 'r6', 'r7'];
    const open = [{ name: SIZE, family: 'f', locations: regions, restrictions: [] }];
    const { az, calls } = fakeAz({ ...signedIn, 'vm list-skus': open, 'vm list-usage': () => [] });
    const result = checkAvailability({ az, sizes: [SIZE], regions });
    assert.deepEqual(calls.filter((c) => c.startsWith('vm list-usage')).map((c) => c.split(' ')[3]), ['r1', 'r2', 'r3', 'r4', 'r5']);
    assert.deepEqual(result.quota.r1, { [SIZE]: { regular: null, spot: null } }, 'an unknown quota is missing, not zero');
  });

  it('AC-43.16 a region closed to the subscription counts as not usable, and the next region gets its quota', () => {
    // Found live (2026-12-23): list-skus --all lists australiacentral2 without a restriction, but the region is
    // open only on request, and list-usage there fails with NoRegisteredProviderFound.
    const regions = ['r1', 'closed', 'r2', 'r3', 'r4', 'r5'];
    const open = [{ name: SIZE, family: 'f', locations: regions, restrictions: [] }];
    const usage = (args) => (args[3] === 'closed' ? { error: "(NoRegisteredProviderFound) No registered resource provider found for location 'closed'" } : []);
    const { az, calls } = fakeAz({ ...signedIn, 'vm list-skus': open, 'vm list-usage': usage });
    const result = checkAvailability({ az, sizes: [SIZE], regions });
    assert.deepEqual(result.restricted.closed, [SIZE]);
    assert.deepEqual(Object.keys(result.quota), ['r1', 'r2', 'r3', 'r4', 'r5'], 'five regions with a quota, the closed one skipped');
    assert.equal(calls.filter((c) => c.startsWith('vm list-usage')).length, 6);
  });

  it('AC-43.16 reports a failed az call instead of hiding it, and never passes a name it did not check', () => {
    const { az } = fakeAz({ 'account show': { id: 'x' }, 'vm list-skus': null });
    assert.throws(() => checkAvailability({ az, sizes: [SIZE], regions: ['eastus'] }), /az vm list-skus failed: Please run az login/);
    assert.throws(() => checkAvailability({ az: fakeAz(signedIn).az, sizes: [SIZE], regions: ['east us; rm'] }), /not a region name/);
  });

  it('AC-43.16 the report marks restricted sizes, shows quota and says Spot capacity is only known at apply', async () => {
    const { fetch } = fakeFetch(pages);
    const { az } = fakeAz(signedIn);
    const text = await priceReport({ sizes: [SIZE], currency: 'USD', fetch, az });
    assert.match(text.split('\n').find((l) => l.startsWith('westus')), /not available to this subscription: Standard_D2ls_v5/);
    assert.match(text, /eastus +Standard_D2ls_v5 +6 +3/);
    assert.match(text, /Spot capacity is only known when terraform apply creates the VM/);
  });
});
