#!/usr/bin/env node
// Checks the server from outside (Slice 50): does the site answer, and is there a recent backup? Run by
// .github/workflows/outside-check.yml, whose failed run GitHub emails to the operator (deploy/README.md, "Check from outside").
//
// The list of backups comes over ssh from the host "coresuite-backup" in ~/.ssh/config, with a key that can only list.
// The run log is public: messages never hold a host name, an address, or the text of an error (it can hold both).
// Uses Node built-ins only.
import { setTimeout as wait } from 'node:timers/promises';
import { pathToFileURL } from 'node:url';
import { newestBackupProblem, parseList, sshServer } from './fetch-backup.mjs';

// The workflow writes the last four to ~/.ssh; they are checked here so that one run names everything that is missing.
const SETTINGS = ['DOMAIN', 'VPS_HOST', 'VPS_USER', 'BACKUP_LIST_SSH_KEY', 'VPS_KNOWN_HOSTS'];
const TRIES = 3;
// A deploy or a restart is over in less than the two waits together.
const WAIT_MS = 60_000;
const TIMEOUT_MS = 15_000;
const LIST_TIMEOUT_MS = 60_000;

/** Calls `attempt` until it returns no problem, up to three times; returns the last problem, or null. */
async function lastProblem(attempt, sleep) {
  let problem = null;
  for (let i = 1; i <= TRIES; i++) {
    problem = await attempt();
    if (problem === null || i === TRIES) break;
    await sleep(WAIT_MS);
  }
  return problem;
}

/** fetch verifies the certificate against the public CAs, so a site with a wrong or expired one counts as down. */
async function siteProblem({ domain, fetchFn }) {
  try {
    const { status } = await fetchFn(`https://${domain}/api/health`, { redirect: 'manual', signal: AbortSignal.timeout(TIMEOUT_MS) });
    return status === 200 ? null : `The site is down: its health page answered HTTP ${status}.`;
  } catch (error) {
    return `The site is down: no answer (${error.cause?.code ?? error.name}).`;
  }
}

async function backupProblem({ list, now }) {
  let names;
  try {
    names = parseList(await list()).map((backup) => backup.name);
  } catch {
    return 'The list of backups could not be read from the server (SSH, the key, or an unexpected answer).';
  }
  return newestBackupProblem(names, now);
}

/** Runs both checks side by side, prints each problem as soon as it is certain, and returns the exit code. */
export async function main({ env, fetchFn = fetch, list = () => sshServer(undefined, { timeout: LIST_TIMEOUT_MS }).list(), sleep = wait, now = Date.now(), out = console }) {
  const missing = SETTINGS.filter((name) => (env[name] ?? '').trim() === '');
  for (const name of missing) out.error(`::error::${name} is missing or empty in the GitHub 'monitoring' environment (deploy/README.md, "Check from outside").`);
  if (missing.length > 0) return 1;

  const report = async (attempt) => {
    const problem = await lastProblem(attempt, sleep);
    if (problem !== null) out.error(`::error::${problem}`);
    return problem === null;
  };
  const passed = await Promise.all([
    report(() => siteProblem({ domain: env.DOMAIN, fetchFn })),
    report(() => backupProblem({ list, now })),
  ]);
  if (passed.includes(false)) return 1;
  out.log('The site answers, and the newest backup is recent.');
  return 0;
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  process.exitCode = await main({ env: process.env });
}
