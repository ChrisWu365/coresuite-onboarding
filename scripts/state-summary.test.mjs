// Slice 44: the list of what a test-server run removes, read from `terraform state pull` (scripts/state-summary.mjs).
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { describe, it } from 'node:test';
import { fileURLToPath } from 'node:url';
import { listResources } from './state-summary.mjs';

const SCRIPT = fileURLToPath(new URL('./state-summary.mjs', import.meta.url));
const state = (resources) => JSON.stringify({ version: 4, resources });

describe('listResources', () => {
  it('AC-44.3 no state at all (nothing pulled) lists nothing', () => {
    assert.deepEqual(listResources(''), []);
    assert.deepEqual(listResources('  \n'), []);
  });

  it('AC-44.3 an empty state after a destroy lists nothing', () => {
    assert.deepEqual(listResources(state([])), []);
  });

  it('AC-44.3 lists managed resources, with their index, and leaves out data sources', () => {
    const text = state([
      { mode: 'data', type: 'azurerm_resource_group', name: 'this', instances: [{}] },
      { mode: 'managed', type: 'azurerm_public_ip', name: 'this', instances: [{}] },
      { mode: 'managed', type: 'azurerm_subnet', name: 'n', instances: [{ index_key: 0 }, { index_key: 1 }] },
    ]);
    assert.deepEqual(listResources(text), ['azurerm_public_ip.this', 'azurerm_subnet.n[0]', 'azurerm_subnet.n[1]']);
  });

  it('AC-44.3 a state that is not JSON is an error, not "nothing to remove"', () => {
    assert.throws(() => listResources('Error: sign-in failed'));
  });
});

describe('state-summary.mjs', () => {
  const run = (input) => spawnSync(process.execPath, [SCRIPT], { input, encoding: 'utf8' });

  it('AC-44.3 prints one resource per line, nothing for no state', () => {
    assert.equal(run(state([{ mode: 'managed', type: 'a_b', name: 'c', instances: [{}] }])).stdout, 'a_b.c\n');
    const none = run('');
    assert.equal(none.status, 0);
    assert.equal(none.stdout, '');
  });

  it('AC-44.3 fails on text that is not a state', () => {
    assert.notEqual(run('not json').status, 0);
  });
});
