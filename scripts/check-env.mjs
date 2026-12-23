#!/usr/bin/env node
// Fails, naming every value that is missing, before a test-server run touches Azure (Slice 44, AC-44.9).
//
//   node scripts/check-env.mjs NAME...
//
// The workflow maps the 'test' environment's variables and secrets into the step's env; this script only asks whether
// each is set. It prints names, never values.
import { pathToFileURL } from 'node:url';

/** The names whose value is unset, empty or only spaces, in the order given. */
export function missingNames(env, names) {
  return names.filter((name) => (env[name] ?? '').trim() === '');
}

/** Returns the exit code: 0 all present, 1 something missing, 2 no names given. */
export function main(names, env) {
  if (names.length === 0) {
    console.error('check-env: give the names to check.');
    return 2;
  }
  const missing = missingNames(env, names);
  for (const name of missing) {
    console.error(`::error::${name} is missing or empty in the GitHub 'test' environment (a variable or a secret; see deploy/README.md, "Test server with Terraform").`);
  }
  return missing.length === 0 ? 0 : 1;
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  process.exitCode = main(process.argv.slice(2), process.env);
}
