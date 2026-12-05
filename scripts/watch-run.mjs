#!/usr/bin/env node
// Waits for a GitHub Actions run to finish and reports its result (AGENTS.md §4 Phase 4).
// Replaces the shell `until ... gh run view ...` loop, which matches no allow rule and so prompted every time.
// `gh run watch` is not used: it can exit before the run ends.
//
// Usage: node scripts/watch-run.mjs <run-id>
// Prints the conclusion and every job's conclusion; exits 0 only when the run concluded "success".

import { execFileSync } from 'node:child_process'
import { setTimeout as sleep } from 'node:timers/promises'

const POLL_SECONDS = 30
// A network blip or a GitHub hiccup must not end the watch; this many failures in a row does.
const MAX_CONSECUTIVE_ERRORS = 10
const PERMANENT_ERROR = /HTTP 404|could not find|gh auth login|ENOENT/i

const arg = process.argv[2] ?? ''
// Only a rebuilt decimal string reaches `gh`, never the raw argument: this sanitises it (SonarCloud S8705),
// so nothing but a plain run id can be passed on as a CLI argument.
const runNumber = /^\d{1,15}$/.test(arg) ? Number.parseInt(arg, 10) : Number.NaN
if (!Number.isSafeInteger(runNumber) || runNumber <= 0) {
  console.error('Usage: node scripts/watch-run.mjs <run-id>   (numeric id from `gh run list`)')
  process.exit(2)
}
const runId = runNumber.toString(10)

function viewRun() {
  const json = execFileSync('gh', ['run', 'view', runId, '--json', 'status,conclusion,displayTitle,url,jobs'], {
    encoding: 'utf8',
    stdio: ['ignore', 'pipe', 'pipe'],
  })
  return JSON.parse(json)
}

let errors = 0
let run
for (;;) {
  try {
    run = viewRun()
    errors = 0
    if (run.status === 'completed') break
  } catch (error) {
    errors++
    const reason = error.stderr?.toString().trim() || error.message
    console.error(`gh run view failed (${errors}/${MAX_CONSECUTIVE_ERRORS}): ${reason}`)
    // An unknown run id or a missing login will not heal by waiting: fail at once instead of after 5 minutes.
    if (PERMANENT_ERROR.test(reason) || errors >= MAX_CONSECUTIVE_ERRORS) process.exit(1)
  }
  await sleep(POLL_SECONDS * 1000)
}

console.log(`Run ${runId}: ${run.conclusion}  (${run.displayTitle})`)
console.log(run.url)
for (const job of run.jobs) console.log(`  ${job.name}: ${job.conclusion || job.status}`)
process.exit(run.conclusion === 'success' ? 0 : 1)
