#!/usr/bin/env node
// Lists the resources in a Terraform state, one per line (Slice 44, AC-44.3).
//
//   terraform state pull | node scripts/state-summary.mjs
//
// `terraform state pull` prints nothing when the state was never written (a `down` before the first `up`) and fails
// on a real error (sign-in, lock); `terraform state list` fails in both cases and so cannot tell them apart. Text that
// is not a state is an error here too, so a failure never reads as "nothing to remove". Data sources are not listed:
// destroy removes nothing for them.
import { readFileSync } from 'node:fs';
import { pathToFileURL } from 'node:url';

/** The managed resources of a state file's text, e.g. `azurerm_subnet.n[0]`; empty text is an empty state. */
export function listResources(text) {
  if (text.trim() === '') return [];
  const state = JSON.parse(text);
  if (!Array.isArray(state.resources)) throw new Error('This is not a Terraform state: it has no resources list.');
  return state.resources
    .filter((r) => r.mode === 'managed')
    .flatMap((r) => {
      const address = `${r.module ? `${r.module}.` : ''}${r.type}.${r.name}`;
      const keyed = (r.instances ?? []).filter((i) => i.index_key !== undefined);
      return keyed.length > 0 ? keyed.map((i) => `${address}[${typeof i.index_key === 'string' ? JSON.stringify(i.index_key) : i.index_key}]`) : [address];
    });
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  try {
    const lines = listResources(readFileSync(0, 'utf8'));
    process.stdout.write(lines.map((l) => `${l}\n`).join(''));
  } catch (error) {
    console.error(`state-summary: ${error.message}`);
    process.exitCode = 1;
  }
}
